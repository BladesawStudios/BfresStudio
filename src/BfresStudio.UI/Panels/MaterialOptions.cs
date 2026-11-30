using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Materials tab's section of shader options: the switches that choose which of the game's shaders draws the material.</summary>
/// <remarks>
/// A game has only the shaders it shipped with, so an option offers only the values there is a shader for, and most offer none. The list starts with those that can be changed; the rest can be
/// shown. A value that needs other settings changed with it says which.
/// </remarks>
internal sealed class MaterialOptions(StudioState state)
{
    private string _filter = "";
    private bool _all;

    public void Draw(MaterialData material, MaterialSelection at, Func<MaterialShaders?> read)
    {
        using Section section = Section.Begin($"Shader Options ({material.Options.Count})###options", false);
        if (!section.Open) return;
        if (material.Options.Count == 0)
        {
            GeneralPage.Dim("No shader options.");
            return;
        }

        MaterialShaders? shaders = read();
        bool loaded = shaders is { Note: null };
        ImGui.PushTextWrapPos(0f);
        GeneralPage.Dim(shaders is null ? "Reading the game's shaders..." : shaders.Note ?? "Only values the game has a shader for are offered.");
        ImGui.PopTextWrapPos();
        ImGui.InputTextWithHint("##option filter", "Filter", ref _filter, 64);
        if (loaded) ImGui.Checkbox("Show those that cannot change", ref _all);
        int shown = 0;
        foreach (var (name, value) in material.Options)
        {
            if (!name.Contains(_filter, StringComparison.OrdinalIgnoreCase)) continue;
            ShaderSetting? setting = shaders?.Find(name, false);
            if (loaded && !_all && setting is not { Alternatives.Count: > 0 }) continue;
            shown++;
            ImGui.PushID(name);
            if (AlternativeCombo.Draw(name, value, setting, Why(shaders, setting)) is { } picked)
                state.Edit(new SetShaderSettings(at.Model, at.Material, picked.Changes));
            ImGui.PopID();
        }

        if (shown == 0) GeneralPage.Dim(_filter.Length > 0 ? "No option matches." : "The game has no shader for another value of any option.");
    }

    private static string Why(MaterialShaders? shaders, ShaderSetting? setting) => (shaders, setting) switch
    {
        (null, _) => "Reading the game's shaders...",
        ({ Note: { } note }, _) => note,
        (_, null) => "This does not choose the shader; the game sets it as it draws.",
        (_, { SetBy: { } info }) => $"Set by the render info {info}.",
        _ => "The game has no shader for another value.",
    };
}
