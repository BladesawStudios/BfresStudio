using BfresSharp.Model;
using BntxSharp;
using static BfresStudio.Import.DocumentChanges;
using Material = BfresSharp.Model.Material.Material;

namespace BfresStudio.Import;

/// <summary>Adds textures to a file, replaces them, deletes them and stores them in another format.</summary>
/// <remarks>
/// A texture the file carries is in a BNTX among its external files, and an edit changes it there. A texture it does not carry is in a texture file of the game: an edit of such a one leaves this file as it
/// is and keeps the texture in the document, for the save to write.
/// </remarks>
internal sealed class TextureEdits(EditedFile edited)
{
    public FileChange AddPicture(ModelDocument doc, AddTexture e) =>
        Add(doc, e.Name, name => TextureBaker.Bake(name, e.Plan, e.Rgba, e.Width, e.Height), new TextureSource(e.Width, e.Height, e.Rgba, e.Plan, e.Plan, true, e.WriteGameFile), e.InTextureFile);

    public FileChange AddFromGame(ModelDocument doc, AddGameTexture e) =>
        Add(doc, e.Name, name => BntxFile.Load(e.Bntx).Textures.FirstOrDefault(t => t.Name == name) ?? throw new InvalidOperationException($"\"{name}\" is not in that texture file."), null, e.InTextureFile, e.Bntx);

    // The texture goes into the first BNTX the file carries, and a file that carries none gets one, unless its textures belong in a texture file of the game.
    private FileChange Add(ModelDocument doc, string wanted, Func<string, BntxTexture> make, TextureSource? source, bool outside, byte[]? copied = null)
    {
        string name = wanted.Trim();
        if (name.Length == 0) throw new InvalidOperationException("A texture needs a name.");
        if (doc.Textures.Any(t => t.Name == name)) throw new InvalidOperationException($"\"{name}\" is already a texture of this file.");
        string? key = edited.File.ExternalFiles.Keys.FirstOrDefault(k => BntxFile.IsBntx(edited.File.ExternalFiles[k].Data.Span));
        if (key is null && outside)
        {
            BntxTexture made = make(name);
            return Held(doc, made, source is null ? null : source with { WriteGameFile = true }, copied ?? Alone(made));
        }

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
        ModelDocument next = Showing(doc, TextureLoader.Describe(texture) with { Source = source }, TextureLoader.Decode(texture));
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

    // The picture is stored where the texture is: in its BNTX, or for a texture of the game's files in the document until the save.
    public FileChange Replace(ModelDocument doc, ReplaceTexture e)
    {
        TextureInfo info = Listed(doc, e.Name);
        if (info.Depth > 1 || info.ArrayLength > 1) throw new InvalidOperationException($"\"{e.Name}\" holds layers, which one picture cannot replace.");
        TextureSource source = new(e.Width, e.Height, e.Rgba, e.Plan, e.Plan, true, true);
        try
        {
            if (info.Shared)
            {
                BntxTexture made = TextureBaker.Bake(e.Name, e.Plan, e.Rgba, e.Width, e.Height);
                return Held(doc, made, source, Alone(made));
            }

            (string key, BntxFile bntx) = Carrying(e.Name);
            BntxTexture texture = bntx.Textures.First(t => t.Name == e.Name);
            TextureBaker.BakeInto(texture, e.Plan, e.Rgba, e.Width, e.Height);
            return Encoded(doc, key, bntx, texture, source);
        }
        catch (NotSupportedException refused)
        {
            throw new InvalidOperationException($"\"{e.Name}\" could not be replaced: {refused.Message}", refused);
        }
    }

    // The file as written, with the textures the document holds for other files put in a BNTX of their own for as long as the writing takes.
    public byte[] Preview(ModelDocument doc, Func<byte[]> write)
    {
        BntxFile bntx = new() { Name = "preview" };
        foreach (TextureInfo info in doc.Textures)
            if (info.Held is { } held) bntx.Textures.Add(BntxFile.Load(held).Textures.First(t => t.Name == info.Name));
        if (bntx.Textures.Count == 0 || edited.File.ExternalStringHashes.Count > 0) return write();
        edited.File.ExternalFiles.Insert(edited.File.ExternalFiles.Count, "studio_preview.bntx", new ExternalFile { Data = bntx.Save() });
        try { return write(); }
        finally { edited.File.ExternalFiles.RemoveAt(edited.File.ExternalFiles.Count - 1); }
    }

    // A BNTX holding only this texture.
    private static byte[] Alone(BntxTexture texture)
    {
        BntxFile bntx = new() { Name = texture.Name };
        bntx.Textures.Add(texture);
        return bntx.Save();
    }

    // The file is left as it is: the texture is in the document, which the save writes it from.
    private static FileChange Held(ModelDocument doc, BntxTexture texture, TextureSource? source, byte[] bntx) =>
        new(Showing(doc, TextureLoader.Describe(texture, shared: true) with { Source = source, Held = bntx }, TextureLoader.Decode(texture)), () => { }, () => { });

    // The document with this texture in the list, in the place of the one of its name if there is one.
    private static ModelDocument Showing(ModelDocument doc, TextureInfo info, TextureImage? image) => doc with
    {
        Textures = doc.Textures.Any(t => t.Name == info.Name) ? [.. doc.Textures.Select(t => t.Name == info.Name ? info : t)] : [.. doc.Textures, info],
        Images = [.. (doc.Images ?? []).Where(i => i.Name != info.Name), .. image is null ? Array.Empty<TextureImage>() : [image]],
    };

    private static TextureInfo Listed(ModelDocument doc, string name) => doc.Textures.FirstOrDefault(t => t.Name == name) ?? throw new InvalidOperationException($"\"{name}\" is not a texture of this file.");

    // Every slot of every material that names the texture is cleared, so nothing is left pointing at it, and the texture leaves the list. A texture this file carries also comes out of the BNTX that holds it (a BNTX that
    // would be left empty cannot be written, so it leaves the file instead); a texture of the game's Tex folder was never in the file, so only the references go and the game's files are not touched.
    public FileChange Delete(ModelDocument doc, DeleteTexture e)
    {
        TextureInfo info = Listed(doc, e.Name);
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
        TextureInfo info = Listed(doc, e.Name);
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

        return Encoded(doc, key, bntx, texture, source);
    }

    // The BNTX with the texture stored again goes into the file, and the texture takes its own place in the list.
    private FileChange Encoded(ModelDocument doc, string key, BntxFile bntx, BntxTexture texture, TextureSource source)
    {
        ExternalFile external = edited.File.ExternalFiles[key];
        ReadOnlyMemory<byte> before = external.Data, after = bntx.Save();
        external.Data = after;
        ModelDocument next = Showing(doc, TextureLoader.Describe(texture) with { Source = source }, TextureLoader.Decode(texture));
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
