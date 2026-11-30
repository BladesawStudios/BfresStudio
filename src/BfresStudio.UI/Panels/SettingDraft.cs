using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Holds the value a setting's controls are changing, until the drag or the typing ends and it becomes one edit.</summary>
/// <remarks>One change is made at a time, so one is held; it is known by the material and setting it belongs to.</remarks>
internal sealed class SettingDraft
{
    private string? _key;
    private MaterialSetting? _held;

    public MaterialSetting Shown(string key, MaterialSetting current) => key == _key && _held is not null ? _held : current;

    public void Hold(string key, MaterialSetting changed) => (_key, _held) = (key, changed);

    // Once no control is in use the held value is given back, once, if it differs from the one the material has.
    public MaterialSetting? Take(string key, MaterialSetting current)
    {
        if (key != _key || _held is not { } held || ImGui.IsAnyItemActive()) return null;
        (_key, _held) = (null, null);
        return held.Holds(current) ? null : held;
    }
}
