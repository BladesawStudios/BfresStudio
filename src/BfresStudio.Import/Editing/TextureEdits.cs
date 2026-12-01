using BfresSharp.Model;
using BntxSharp;
using static BfresStudio.Import.DocumentChanges;
using Material = BfresSharp.Model.Material.Material;

namespace BfresStudio.Import;

/// <summary>Adds textures to a file, deletes them and stores them in another format.</summary>
/// <remarks>A texture the file carries is in a BNTX among its external files. A file that carries none keeps its textures in the game's own folders.</remarks>
internal sealed class TextureEdits(EditedFile edited)
{
    public FileChange AddPicture(ModelDocument doc, AddTexture e) =>
        Add(doc, e.Name, name => TextureBaker.Bake(name, e.Plan, e.Rgba, e.Width, e.Height), new TextureSource(e.Width, e.Height, e.Rgba, e.Plan, e.Plan, true, e.WriteGameFile));

    public FileChange AddFromGame(ModelDocument doc, AddGameTexture e) =>
        Add(doc, e.Name, name => BntxFile.Load(e.Bntx).Textures.FirstOrDefault(t => t.Name == name) ?? throw new InvalidOperationException($"\"{name}\" is not in that texture file."));

    // The texture goes into the first BNTX the file carries. A file that carries none keeps its textures in the game's Tex folder, which an edit of this file cannot add to.
    private FileChange Add(ModelDocument doc, string wanted, Func<string, BntxTexture> make, TextureSource? source = null)
    {
        string name = wanted.Trim();
        if (name.Length == 0) throw new InvalidOperationException("A texture needs a name.");
        if (doc.Textures.Any(t => t.Name == name)) throw new InvalidOperationException($"\"{name}\" is already a texture of this file.");
        string? key = edited.File.ExternalFiles.Keys.FirstOrDefault(k => BntxFile.IsBntx(edited.File.ExternalFiles[k].Data.Span));
        bool created = false;
        if (key is null)
        {
            // A file with no BNTX of its own gets one. A file that lists its externals as hashes (the module system's) cannot hold an embedded file.
            if (edited.File.ExternalStringHashes.Count > 0) throw new InvalidOperationException("This file lists its external files by hash, so it cannot carry textures of its own.");
            key = "textures.bntx";
            created = true;
        }

        // A new BNTX cannot be written empty, so it is put in the file once it has its first texture.
        ExternalFile external = created ? new ExternalFile() : edited.File.ExternalFiles[key];
        ReadOnlyMemory<byte> before = external.Data;
        BntxFile bntx = created ? new BntxFile { Name = "textures" } : BntxFile.Load(before.Span);
        BntxTexture texture = make(name);
        bntx.Textures.Add(texture);
        ReadOnlyMemory<byte> after = bntx.Save();
        external.Data = after;
        if (created) edited.File.ExternalFiles.Insert(edited.File.ExternalFiles.Count, key, external);
        TextureImage? image = TextureLoader.Decode(texture);
        ModelDocument next = doc with
        {
            Textures = [.. doc.Textures, TextureLoader.Describe(texture) with { Source = source }],
            Images = image is null ? doc.Images : [.. doc.Images ?? [], image],
        };
        return new(next, () =>
        {
            external.Data = before;
            if (created) edited.File.ExternalFiles.RemoveAt(edited.File.ExternalFiles.Count - 1);
        }, () =>
        {
            if (created) edited.File.ExternalFiles.Insert(edited.File.ExternalFiles.Count, key, external);
            external.Data = after;
        });
    }

    // Every slot of every material that names the texture is cleared, so nothing is left pointing at it, and the texture leaves the list. A texture this file carries also comes out of the BNTX that holds it (a BNTX that
    // would be left empty cannot be written, so it leaves the file instead); a texture of the game's Tex folder was never in the file, so only the references go and the game's files are not touched.
    public FileChange Delete(ModelDocument doc, DeleteTexture e)
    {
        TextureInfo info = doc.Textures.FirstOrDefault(t => t.Name == e.Name) ?? throw new InvalidOperationException($"\"{e.Name}\" is not a texture of this file.");
        List<(Material Material, int Slot, int Model, int Index)> slots = [];
        for (int m = 0; m < edited.File.Models.Count; m++)
        {
            ResModel model = edited.File.Models.Values[m];
            for (int i = 0; i < model.Materials.Count; i++)
            {
                Material material = model.Materials.Values[i];
                for (int slot = 0; slot < material.TextureRefs.Count; slot++)
                    if (material.TextureRefs[slot] == e.Name) slots.Add((material, slot, m, i));
            }
        }

        (string? key, BntxFile? bntx) = info.Shared ? default : Carrying(e.Name);

        ExternalFile? external = key is null ? null : edited.File.ExternalFiles[key];
        int at = key is null ? -1 : edited.File.ExternalFiles.IndexOf(key);
        ulong? hash = key is null ? null : edited.File.ExternalFiles.HashOf(at);
        ReadOnlyMemory<byte> before = external?.Data ?? default;
        bool emptied = bntx is not null && bntx.Textures.Count == 1;
        ReadOnlyMemory<byte> after = default;
        if (bntx is not null && !emptied)
        {
            bntx.Textures.RemoveAll(t => t.Name == e.Name);
            after = bntx.Save();
        }

        Action reapply = () =>
        {
            foreach ((Material material, int slot, _, _) in slots) material.TextureRefs[slot] = "";
            if (key is null || external is null) return;
            if (emptied) edited.File.ExternalFiles.RemoveAt(edited.File.ExternalFiles.IndexOf(key));
            else external.Data = after;
        };
        reapply();
        ModelDocument next = doc with
        {
            Textures = [.. doc.Textures.Where(t => t.Name != e.Name)],
            Images = doc.Images?.Where(i => i.Name != e.Name).ToList(),
        };
        foreach (IGrouping<(int Model, int Index), (Material Material, int Slot, int Model, int Index)> group in slots.GroupBy(s => (s.Model, s.Index)))
        {
            HashSet<int> cleared = [.. group.Select(s => s.Slot)];
            next = ReplaceMaterial(next, group.Key.Model, group.Key.Index, m => m with { Textures = [.. m.Textures.Select((t, i) => cleared.Contains(i) ? t with { Texture = "" } : t)] });
        }

        return new(next, () =>
        {
            foreach ((Material material, int slot, _, _) in slots) material.TextureRefs[slot] = e.Name;
            if (key is null || external is null) return;
            if (emptied) edited.File.ExternalFiles.Insert(Math.Min(at, edited.File.ExternalFiles.Count), key, external, hash);
            external.Data = before;
        }, reapply);
    }

    // The texture is encoded again in the picked format and takes its own place in its BNTX and in the list.
    public FileChange SetFormat(ModelDocument doc, SetTextureFormat e)
    {
        TextureInfo info = doc.Textures.FirstOrDefault(t => t.Name == e.Name) ?? throw new InvalidOperationException($"\"{e.Name}\" is not a texture of this file.");
        if (info.Stored is not { } stored) throw new InvalidOperationException($"The format of \"{e.Name}\" cannot be changed here.");
        (string key, BntxFile bntx) = Carrying(e.Name);
        BntxTexture texture = bntx.Textures.First(t => t.Name == e.Name);
        TextureSource source;
        try
        {
            source = info.Source ?? TextureBaker.SourceOf(texture, stored);
            TexturePlan plan = Wanted(source, e);
            if (plan.Target == source.Plan.Target) throw new InvalidOperationException("The texture is already stored that way.");
            TextureBaker.BakeInto(texture, plan, source.Rgba, source.Width, source.Height);
            source = source with { Plan = plan, WriteGameFile = true };
        }
        catch (NotSupportedException refused)
        {
            throw new InvalidOperationException($"\"{e.Name}\" could not be stored that way: {refused.Message}", refused);
        }

        ExternalFile external = edited.File.ExternalFiles[key];
        ReadOnlyMemory<byte> before = external.Data, after = bntx.Save();
        external.Data = after;
        TextureImage? image = TextureLoader.Decode(texture);
        ModelDocument next = doc with
        {
            Textures = [.. doc.Textures.Select(t => t.Name == e.Name ? TextureLoader.Describe(texture) with { Source = source } : t)],
            Images = [.. (doc.Images ?? []).Where(i => i.Name != e.Name), .. image is null ? Array.Empty<TextureImage>() : [image]],
        };
        return new(next, () => external.Data = before, () => external.Data = after);
    }

    // The BNTX among the file's externals that holds the texture of this name.
    private (string Key, BntxFile Bntx) Carrying(string name)
    {
        foreach (string key in edited.File.ExternalFiles.Keys)
        {
            ReadOnlyMemory<byte> data = edited.File.ExternalFiles[key].Data;
            if (!BntxFile.IsBntx(data.Span)) continue;
            BntxFile loaded = BntxFile.Load(data.Span);
            if (loaded.Textures.Any(t => t.Name == name)) return (key, loaded);
        }

        throw new InvalidOperationException($"\"{name}\" could not be found in this file's textures.");
    }

    private static TexturePlan Wanted(TextureSource source, SetTextureFormat e)
    {
        if (e.Format is { } format) return FormatChoices.Apply(source.Base, e.Name, format, PictureTraitsReader.Measure(source.Rgba, source.Width, source.Height));
        return source.HasAutomatic ? source.Base : throw new InvalidOperationException($"\"{e.Name}\" was not added from a picture, so there is no automatic choice for it.");
    }
}
