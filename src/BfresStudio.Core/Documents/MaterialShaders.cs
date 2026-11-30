namespace BfresStudio;

/// <summary>One value given to a shader option of a material, or to one of its render infos.</summary>
/// <remarks><see cref="Value"/> is written as the material would hold it.</remarks>
public sealed record SettingChange(string Name, bool RenderInfo, string Value);

/// <summary>A value a setting that chooses a shader can take, with every change taking it needs.</summary>
/// <remarks>The first of <see cref="Changes"/> is the setting's own; the rest are the other settings that must change so that the game has a program for the material.</remarks>
public sealed record ShaderAlternative(string Value, IReadOnlyList<SettingChange> Changes)
{
    // The other changes in words, one on a line; empty where there are none.
    public string Others => string.Join('\n', Changes.Skip(1).Select(c => $"{c.Name} = {c.Value}"));
}

/// <summary>A shader option or render info of a material that chooses the shader, with the values it can be changed to.</summary>
/// <remarks>
/// <see cref="Alternatives"/> leaves out the value held now. <see cref="Default"/> is what an option left at the default takes, and <see cref="SetBy"/> names the render info that decides an option,
/// which then cannot be changed by itself.
/// </remarks>
public sealed record ShaderSetting(string Name, bool RenderInfo, IReadOnlyList<ShaderAlternative> Alternatives, string? Default = null, string? SetBy = null)
{
    /// <summary>What a material holds for an option it leaves at the default.</summary>
    public const string LeftAtDefault = "<Default Value>";

    // A value as an editor shows it: one left at the default says what that is.
    public string Shown(string value) => value != LeftAtDefault ? value : Default is { } usual ? $"Default ({usual})" : "Default";

    // An alternative as a list shows it, with how many other settings change along with it.
    public string Label(ShaderAlternative alternative) => alternative.Changes.Count > 1 ? $"{Shown(alternative.Value)}   (+{alternative.Changes.Count - 1})" : Shown(alternative.Value);
}

/// <summary>What of a material's shader can be changed.</summary>
/// <remarks><see cref="Note"/> says why nothing can, and is null otherwise. An option or render info that is not among <see cref="Settings"/> does not choose a program of this shader.</remarks>
public sealed record MaterialShaders(string? Note, IReadOnlyList<ShaderSetting> Settings)
{
    public ShaderSetting? Find(string name, bool renderInfo) => Settings.FirstOrDefault(s => s.Name == name && s.RenderInfo == renderInfo);

    public static MaterialShaders Locked(string why) => new(why, []);
}

/// <summary>Says which shader settings of a material the game has programs for.</summary>
/// <remarks>Answering reads the game's shader archives, so it can take a while; it may be asked from any thread.</remarks>
public interface IShaderSource
{
    MaterialShaders Of(ModelDocument document, MaterialData material);
}
