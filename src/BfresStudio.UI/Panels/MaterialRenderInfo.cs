using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Materials tab's section of render info: how the engine draws the material, such as its blending, depth test, culling and shadows.</summary>
/// <remarks>
/// Most render info can be given any value. The few that choose the shader offer only what the game has a shader for, and changing one may change other settings with it, which the list says.
/// </remarks>
internal sealed class MaterialRenderInfo(StudioState state)
{
    private readonly SettingDraft _draft = new();
    private string _filter = "";

    public void Draw(MaterialData material, MaterialSelection at, Func<MaterialShaders?> read)
    {
        IReadOnlyList<MaterialSetting> infos = material.RenderInfos ?? [];
        using Section section = Section.Begin($"Render Info ({infos.Count})###render info", false);
        if (!section.Open) return;
        if (infos.Count == 0) GeneralPage.Dim("No render info.");
        else ImGui.InputTextWithHint("##render info filter", "Filter", ref _filter, 64);
        MaterialShaders? shaders = infos.Count == 0 ? null : read();
        foreach (MaterialSetting info in infos)
        {
            if (!info.Name.Contains(_filter, StringComparison.OrdinalIgnoreCase)) continue;
            string key = $"{at.Model}.{at.Material}.{info.Name}";
            ImGui.PushID(key);
            if (info.Count == 0) AlternativeCombo.Fixed(info.Name, "not set", "The material gives this no value, and the studio cannot add one.");
            else if (RenderInfoWords.ChoosesShader(info.Name) && info.Kind == MaterialSettingKind.Text && (shaders is not { Note: null } || shaders.Find(info.Name, true) is not null))
                Choosing(info, at, shaders);
            else if (info.Kind == MaterialSettingKind.Text) Words(info, at);
            else
            {
                if (SettingFields.Draw(_draft.Shown(key, info)) is { } changed) _draft.Hold(key, changed);
                if (_draft.Take(key, info) is { } finished) Set(at, finished);
            }

            ImGui.PopID();
        }
    }

    private void Choosing(MaterialSetting info, MaterialSelection at, MaterialShaders? shaders)
    {
        string why = shaders is null ? "Reading the game's shaders..." : shaders.Note ?? "The game has no shader for another value.";
        if (AlternativeCombo.Draw(info.Name, info.Words[0], shaders?.Find(info.Name, true), why) is { } picked)
            state.Edit(new SetShaderSettings(at.Model, at.Material, picked.Changes));
    }

    // A switch is a check box, a word the games are known to use is picked from a list, and anything else is typed.
    private void Words(MaterialSetting info, MaterialSelection at)
    {
        IReadOnlyList<string> known = RenderInfoWords.Of(info.Name);
        for (int i = 0; i < info.Count; i++)
        {
            string label = i == 0 ? info.Name : $"{info.Name} {i + 1}", word = info.Words[i];
            string? picked = null;
            if (known is ["false", "true"] or ["0", "1"] && known.Contains(word))
            {
                bool on = word == known[1];
                SettingRow.Beside(label);
                if (ImGui.Checkbox("##" + label, ref on)) picked = known[on ? 1 : 0];
            }
            else if (known.Count > 0) picked = Pick(label, word, known);
            else
            {
                SettingRow.Beside(label);
                picked = Props.Field($"{at.Model}.{at.Material}.{label}", word);
            }

            if (picked is not null && picked != word) Set(at, info with { Words = [.. info.Words.Select((w, k) => k == i ? picked : w)] });
        }
    }

    private static string? Pick(string label, string current, IReadOnlyList<string> words)
    {
        string? picked = null;
        SettingRow.Beside(label);
        ImGui.PushID(label);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - 8f);
        if (ImGui.BeginCombo("##word", current))
        {
            foreach (string word in words)
                if (ImGui.Selectable(word, word == current)) picked = word;
            ImGui.EndCombo();
        }

        ImGui.PopID();
        return picked;
    }

    private void Set(MaterialSelection at, MaterialSetting setting) => state.Edit(new SetMaterialSetting(at.Model, at.Material, true, setting));
}
