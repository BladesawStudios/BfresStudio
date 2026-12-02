using BfresSharp.Model;
using BfresSharp.Model.Animation;
using BfresSharp.Model.Material;
using BntxSharp;

namespace BfresStudio.Import;

/// <summary>Renames a texture the file carries, with everything that names it.</summary>
/// <remarks>
/// The name is changed in the BNTX, in every material slot, in the texture lists of the material animations, and in the document's textures, pictures and clips. A game texture is never renamed, as the game's own
/// files and its other models name it.
/// </remarks>
internal sealed class TextureRenames(EditedFile edited, TextureEdits textures)
{
    public FileChange Rename(ModelDocument doc, RenameTexture e)
    {
        string name = e.NewName.Trim();
        TextureInfo info = doc.Textures.FirstOrDefault(t => t.Name == e.Name) ?? throw new InvalidOperationException($"\"{e.Name}\" is not a texture of this file.");
        if (name.Length == 0) throw new InvalidOperationException("A texture needs a name.");
        if (name == e.Name) throw new InvalidOperationException($"The texture is already called \"{name}\".");
        if (doc.Textures.Any(t => t.Name == name)) throw new InvalidOperationException($"\"{name}\" is already a texture of this file.");
        if (info.Shared) throw new InvalidOperationException($"\"{e.Name}\" is a game texture, which the game names.");
        (string key, BntxFile bntx) = textures.Carrying(e.Name);
        ExternalFile external = edited.File.ExternalFiles[key];
        ReadOnlyMemory<byte> before = external.Data;
        bntx.Textures.First(t => t.Name == e.Name).Name = name;
        ReadOnlyMemory<byte> after = bntx.Save();
        List<(List<string> Names, int Index)> uses = Uses(e.Name);
        Action<string, ReadOnlyMemory<byte>> set = (value, data) =>
        {
            external.Data = data;
            foreach ((List<string> names, int index) in uses) names[index] = value;
        };
        set(name, after);
        return new(Renamed(doc, e.Name, name), () => set(e.Name, before), () => set(name, after));
    }

    // Every place in the file that holds the name: material slots, and the textures that material animations choose from.
    private List<(List<string>, int)> Uses(string name)
    {
        List<(List<string>, int)> uses = [];
        foreach (ResModel model in edited.File.Models.Values)
            foreach (Material material in model.Materials.Values)
                Find(material.TextureRefs, name, uses);
        foreach (MaterialAnim anim in edited.File.MaterialAnims.Values) Find(anim.TextureNames, name, uses);
        return uses;
    }

    private static void Find(List<string> names, string name, List<(List<string>, int)> uses)
    {
        for (int i = 0; i < names.Count; i++)
            if (names[i] == name) uses.Add((names, i));
    }

    private static ModelDocument Renamed(ModelDocument doc, string old, string name) => doc with
    {
        Textures = [.. doc.Textures.Select(t => t.Name == old ? t with { Name = name } : t)],
        Images = doc.Images?.Select(i => i.Name == old ? i with { Name = name } : i.Name.EndsWith(':' + old) ? i with { Name = i.Name[..^old.Length] + name } : i).ToList(),
        Models = [.. doc.Models.Select(m => m with { Materials = [.. m.Materials.Select(x => x with { Textures = [.. x.Textures.Select(t => t.Texture == old ? t with { Texture = name } : t)] })] })],
        Animations = doc.Animations?.Select(a => a is MaterialClip clip ? Clip(clip, old, name) : a).ToList(),
    };

    private static AnimationClip Clip(MaterialClip clip, string old, string name) => clip with
    {
        Textures = [.. clip.Textures.Select(t => t == old ? name : t)],
        Images = [.. clip.Images.Select(i => i.Name == old ? i with { Name = name } : i)],
    };
}
