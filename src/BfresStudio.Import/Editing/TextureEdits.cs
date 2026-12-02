using BfresSharp.Model;
using BntxSharp;
using static BfresStudio.Import.DocumentChanges;
using Material = BfresSharp.Model.Material.Material;

namespace BfresStudio.Import;

/// <summary>Adds textures to a file, replaces them, deletes them and stores them in another format.</summary>
/// <remarks>
/// A texture the file carries is in a BNTX among its external files, and an edit changes it there. A texture it does not carry is in a texture file of the game: an edit of such a one leaves this file as it
/// is and keeps the texture in the document, for the save to write into the mod.
/// </remarks>
internal sealed class TextureEdits(EditedFile edited)
{
    public FileChange AddPicture(ModelDocument doc, AddTexture e) =>
        Add(doc, e.Name, name => TextureBaker.Bake(name, e.Plan, e.Rgba, e.Width, e.Height), new TextureSource(e.Width, e.Height, e.Rgba, e.Plan, e.Plan, true, e.WriteGameFile), e.InTextureFile);

    public FileChange AddFromGame(ModelDocument doc, AddGameTexture e) =>
        Add(doc, e.Name, name => BntxFile.Load(e.Bntx).Textures.FirstOrDefault(t => t.Name == name) ?? throw new InvalidOperationException($"\"{name}\" is not in that texture file."), null, e.InTextureFile, e.Bntx);

    // Goes into the file's first BNTX, creating one if needed, unless it belongs in a game texture file.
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
            // Files listing externals by hash can't embed one.
            if (edited.File.ExternalStringHashes.Count > 0) throw new InvalidOperationException("This file lists its external files by hash, so it cannot carry textures of its own.");
            key = "textures.bntx";
            created = true;
        }

        // An empty BNTX can't be written, so it is added with its first texture.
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

    // Stored in the file's BNTX, or held in the document for a game texture until saving.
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

    // Writes with the held textures temporarily embedded.
    public byte[] Preview(ModelDocument doc, Func<byte[]> write)
    {
        BntxFile bntx = new() { Name = "preview" };
        foreach (TextureInfo info in doc.Textures)
            if (info.Held is { } held && info.Source is not null) bntx.Textures.Add(BntxFile.Load(held).Textures.First(t => t.Name == info.Name));
        if (bntx.Textures.Count == 0 || edited.File.ExternalStringHashes.Count > 0) return write();
        edited.File.ExternalFiles.Insert(edited.File.ExternalFiles.Count, "studio_preview.bntx", new ExternalFile { Data = bntx.Save() });
        try { return write(); }
        finally { edited.File.ExternalFiles.RemoveAt(edited.File.ExternalFiles.Count - 1); }
    }

    private static byte[] Alone(BntxTexture texture)
    {
        BntxFile bntx = new() { Name = texture.Name };
        bntx.Textures.Add(texture);
        return bntx.Save();
    }

    // Held in the document for the save to write.
    private static FileChange Held(ModelDocument doc, BntxTexture texture, TextureSource? source, byte[] bntx) =>
        new(Showing(doc, TextureLoader.Describe(texture, shared: true) with { Source = source, Held = bntx }, TextureLoader.Decode(texture)), () => { }, () => { });

    private static ModelDocument Showing(ModelDocument doc, TextureInfo info, TextureImage? image) => doc with
    {
        Textures = doc.Textures.Any(t => t.Name == info.Name) ? [.. doc.Textures.Select(t => t.Name == info.Name ? info : t)] : [.. doc.Textures, info],
        Images = [.. (doc.Images ?? []).Where(i => i.Name != info.Name), .. image is null ? Array.Empty<TextureImage>() : [image]],
    };

    private static TextureInfo Listed(ModelDocument doc, string name) => doc.Textures.FirstOrDefault(t => t.Name == name) ?? throw new InvalidOperationException($"\"{name}\" is not a texture of this file.");

    // Clears every material slot naming it. An embedded texture leaves its BNTX (an emptied BNTX is removed); game files are never touched.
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

    public FileChange SetFormat(ModelDocument doc, SetTextureFormat e) => Restore(doc, e.Name, source => Wanted(source, e));

    public FileChange SetChannels(ModelDocument doc, SetTextureChannels e) => Restore(doc, e.Name, source =>
    {
        StoredFormat format = source.Plan.Target;
        if (e.Swizzle.Length != 4 || !e.Swizzle.All("RGBA01".Contains) || !FormatChoices.Fits(format.Family, e.Swizzle)) throw new InvalidOperationException($"{format.Family} cannot be read as {e.Swizzle}.");
        return FormatChoices.Map(source.Base, e.Name, format, e.Swizzle, Traits(source));
    });

    // Encodes a texture again from its picture, as the plan wanted for it says.
    private FileChange Restore(ModelDocument doc, string name, Func<TextureSource, TexturePlan> wanted)
    {
        TextureInfo info = Listed(doc, name);
        if (info.Stored is not { } stored) throw new InvalidOperationException($"The format of \"{name}\" cannot be changed here.");
        (string Key, BntxFile Bntx)? carried = info.Shared ? null : Carrying(name);
        BntxTexture? texture = carried?.Bntx.Textures.First(t => t.Name == name);
        try
        {
            TextureSource source = info.Source ?? (texture is null ? GameTexture.Source(info, stored) : TextureBaker.SourceOf(texture, stored));
            TexturePlan plan = wanted(source);
            if (plan.Target == source.Plan.Target && plan.Swizzle == source.Plan.Swizzle) throw new InvalidOperationException("The texture is already stored that way.");
            source = source with { Plan = plan, WriteGameFile = true };
            if (carried is not { } own || texture is null)
            {
                BntxTexture made = TextureBaker.Bake(name, plan, source.Rgba, source.Width, source.Height);
                return Held(doc, made, source, Alone(made));
            }

            TextureBaker.BakeInto(texture, plan, source.Rgba, source.Width, source.Height);
            return Encoded(doc, own.Key, own.Bntx, texture, source);
        }
        catch (NotSupportedException refused)
        {
            throw new InvalidOperationException($"\"{name}\" could not be stored that way: {refused.Message}", refused);
        }
    }

    private FileChange Encoded(ModelDocument doc, string key, BntxFile bntx, BntxTexture texture, TextureSource source)
    {
        ExternalFile external = edited.File.ExternalFiles[key];
        ReadOnlyMemory<byte> before = external.Data, after = bntx.Save();
        external.Data = after;
        ModelDocument next = Showing(doc, TextureLoader.Describe(texture) with { Source = source }, TextureLoader.Decode(texture));
        return new(next, () => external.Data = before, () => external.Data = after);
    }

    internal (string Key, BntxFile Bntx) Carrying(string name)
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
        if (e.Format is { } format) return FormatChoices.Reformat(source.Base, source.Plan, e.Name, format, Traits(source));
        return source.HasAutomatic ? source.Base : throw new InvalidOperationException($"\"{e.Name}\" was not added from a picture, so there is no automatic choice for it.");
    }

    private static PictureTraits Traits(TextureSource source) => PictureTraitsReader.Measure(source.Rgba, source.Width, source.Height);
}
