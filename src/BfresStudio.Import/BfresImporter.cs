using System.Numerics;
using BfresSharp;
using BfresSharp.Container;
using BfresSharp.Model;
using BfresSharp.Model.Skeleton;
using BntxSharp;

namespace BfresStudio.Import;

/// <summary>Reads a BFRES file into a <see cref="ModelDocument"/>: every model's shapes posed in the bind pose, its materials, and the textures the file carries.</summary>
/// <remarks>
/// Only the Switch layout is read; a Wii U file raises <see cref="InvalidDataException"/> with a message the UI shows. Shapes are read by <see cref="ShapeReader"/>. Textures the file does not carry are
/// looked up by name where the game keeps them.
/// </remarks>
public static class BfresImporter
{
    public static ModelDocument Load(string path, IEnumerable<string> romfsPaths)
    {
        IReadOnlyList<string> folders = [.. romfsPaths];
        return LoadBytes(ModelFiles.ReadBytes(path, folders), path, folders);
    }

    /// <summary>Reads model bytes as <see cref="Load"/> reads a file, with the game's textures and example models found from the path: for a model as it would be written, not as it is on disk.</summary>
    public static ModelDocument LoadBytes(byte[] bytes, string path, IEnumerable<string> romfsPaths)
    {
        IReadOnlyList<string> folders = [.. romfsPaths];
        string? romfs = GameFolders.For(path, bytes, folders);
        if (romfs is null) return Read(bytes, path);
        // Textures the file does not carry are looked up by name where the game keeps them.
        using TextureSources sources = new(path, romfs, folders);
        return Read(bytes, path, sources.Find, sources.Names, ReadModel(romfs));
    }

    // Reads a model file of the game (decompressed) by its path relative to the romfs, for a material to be copied from.
    private static Func<string, byte[]?> ReadModel(string romfs)
    {
        ZsDicSharp.ZsDic? dictionaries = null;
        return relative =>
        {
            if (!File.Exists(Path.Combine(romfs, relative))) return null;
            // Only a game with zstd files has dictionaries to load.
            if (dictionaries is null && ModelFiles.HasDictionaries(romfs)) dictionaries = ZsDicSharp.ZsDic.FromRomfs(romfs);
            return ModelFiles.ReadModel(romfs, relative, dictionaries);
        };
    }

    public static ModelDocument Read(byte[] bytes, string path, Func<string, byte[]?>? external = null, IReadOnlyDictionary<ulong, string>? names = null, Func<string, byte[]?>? readExample = null)
    {
        ResFile file;
        try { file = BfresFile.Read(bytes); }
        catch (Exception e) when (e is not OutOfMemoryException) { throw new InvalidDataException($"{Path.GetFileName(path)} is not a BFRES model file: {e.Message}", e); }
        if (file.Platform == BfresPlatform.WiiU) throw new InvalidDataException("Wii U BFRES files are not supported yet; only the Switch layout is read.");
        List<ModelData> models = [.. file.Models.Select(m => Model(m.Value, names))];
        List<AnimationClip> clips = AnimationReader.Clips(file, names);
        // Every texture the file carries is decoded so the Textures tab can show it. Every texture a material names or one of the file's animations swaps to is wanted: the ones the file does not carry come
        // from the game's folders and are listed as shared.
        var wanted = models.SelectMany(m => m.Materials).SelectMany(m => m.Textures).Select(t => t.Texture).Concat(clips.OfType<MaterialClip>().SelectMany(c => c.Textures))
            .Where(t => t.Length > 0 && !t.Equals("dummy", StringComparison.OrdinalIgnoreCase)).ToHashSet();
        foreach (string albedo in models.SelectMany(m => m.Materials).Select(AlbedoPicker.Pick).OfType<string>()) wanted.Add(albedo);
        foreach (var embedded in file.ExternalFiles)
            if (BntxFile.IsBntx(embedded.Value.Data.Span))
                try { foreach (BntxTexture texture in BntxFile.Load(embedded.Value.Data.Span).Textures) wanted.Add(texture.Name); }
                catch (Exception e) when (e is InvalidDataException or ArgumentException or NotSupportedException or IndexOutOfRangeException) { }
        var (infos, images) = TextureLoader.Load(file, wanted, external);
        // A Switch 2 game plays its animations at twice the rate of a Switch one.
        float rate = file.Platform == BfresPlatform.Switch2 ? 2f * Playback.FramesPerSecond : Playback.FramesPerSecond;
        return new ModelDocument(path, file.Platform.ToString(), file.Version.ToString(), models, infos, images, new BfresEditor(file, readExample, names), clips) { FramesPerSecond = rate };
    }

    private static ModelData Model(ResModel model, IReadOnlyDictionary<ulong, string>? names)
    {
        Matrix4x4[] world = WorldMatrices(model.Skeleton);
        var shapes = model.Shapes.Select(s => ShapeReader.Shape(model, s.Value, world)).ToList();
        var materials = model.Materials.Select(m => Material(m.Value, names)).ToList();
        return new ModelData(model.Name, shapes, materials, Bones(model.Skeleton, world), ScalingOf(model.Skeleton));
    }

    internal static List<BoneData> Bones(Skeleton skeleton, Matrix4x4[] world) => [.. skeleton.Bones.Values.Select((b, i) =>
        new BoneData(b.Name, b.ParentIndex, b.Position, RotationOf(b), b.Scale, world[i].Translation, b.Visible, Compensates(b)))];

    internal static Matrix4x4[] WorldMatrices(Skeleton skeleton) => BoneMath.World(
        [.. skeleton.Bones.Values.Select(b => new BoneLocal(b.ParentIndex, b.Scale, RotationOf(b).Matrix, b.Position, Compensates(b)))], ScalingOf(skeleton));

    private const uint SegmentScaleCompensate = 0x800000;

    private static BoneRotation RotationOf(Bone bone) => new(bone.Rotation, bone.FlagsRotation != BoneFlagsRotation.EulerXYZ);

    private static bool Compensates(Bone bone) => (bone.RawFlags & SegmentScaleCompensate) != 0;

    private static BoneScaling ScalingOf(Skeleton skeleton) => (BoneScaling)((skeleton.RawFlags >> 8) & 3);

    internal static MaterialData Material(BfresSharp.Model.Material.Material material, IReadOnlyDictionary<ulong, string>? names)
    {
        BfresSharp.Model.Material.ShaderAssign assign = material.ShaderAssign;
        var options = assign.ShaderOptions.Select(o => new KeyValuePair<string, string>(Named(o.Key, names), o.Value)).ToList();
        var textures = new List<MaterialTexture>();
        for (int i = 0; i < material.TextureRefs.Count; i++)
            textures.Add(new MaterialTexture(i < material.Samplers.Count ? Named(material.Samplers.Keys[i], names) : $"#{i}", material.TextureRefs[i]));
        var assigns = assign.SamplerAssigns.Keys.Select(k => new KeyValuePair<string, string>(Named(k, names), Named(assign.SamplerAssigns[k], names))).ToList();
        return new MaterialData(Named(material.Name, names), assign.ShaderArchiveName, assign.ShadingModelName, options, textures, material.ShaderParams.Count, material.RenderInfos.Count, material.Visible, MaterialStateReader.AlphaClipOf(material, names), SamplerAssigns: assigns, Params: MaterialStateReader.ParamsOf(material, names), Blend: MaterialStateReader.BlendOf(material, names), Turns: MaterialStateReader.TurnsOf(material, names), Modes: MaterialStateReader.ModesOf(material, names),
            Parameters: MaterialSettings.Parameters(material, names), RenderInfos: MaterialSettings.RenderInfos(material, names));
    }

    /// <summary>A name the file stores as a hash (0x and sixteen hex digits) shown by its name from the game's ExternalBinaryString table; any other name, or a hash the table lacks, is returned as it is.</summary>
    public static string Named(string name, IReadOnlyDictionary<ulong, string>? names) =>
        names is not null && name is { Length: 18 } && name.StartsWith("0x", StringComparison.Ordinal)
        && ulong.TryParse(name.AsSpan(2), System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out ulong hash)
        && names.TryGetValue(hash, out string? known) ? known : name;
}
