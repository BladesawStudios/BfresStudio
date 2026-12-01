using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The renaming of a row of the outliner in its place.</summary>
/// <remarks>One row at a time is renamed. Enter, or leaving the field after a change, commits the name, and Escape gives it up.</remarks>
internal sealed class OutlinerRename
{
    private string? _row;
    private string _text = "";
    private bool _focus;

    // F2 on the row that is the selection, or a double click on a row that did something else with neither click, starts renaming it.
    public void Offer(string id, string current, bool selected, bool taken)
    {
        if (selected && ImGui.IsKeyPressed(ImGuiKey.F2, false) && !ImGui.GetIO().WantTextInput) Start(id, current);
        if (ImGui.IsItemHovered() && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left) && !taken) Start(id, current);
    }

    // Draws the text field in place of the row being renamed. Returns true while it is the one being renamed; newName is set on the frame the name is committed.
    public bool Draw(string id, string current, int depth, out string? newName)
    {
        newName = null;
        if (_row != id) return false;
        float left = 4f + depth * OutlinerRow.Indent + 37f - 6f;
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + left);
        ImGui.SetNextItemWidth(-6f);
        if (_focus)
        {
            ImGui.SetKeyboardFocusHere();
            _focus = false;
        }

        bool enter = ImGui.InputText("##rename", ref _text, 128, ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.AutoSelectAll);
        bool leaving = ImGui.IsItemDeactivated();
        if (ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            _row = null;
            return true;
        }

        if (enter || leaving)
        {
            string typed = _text.Trim();
            if (typed.Length > 0 && typed != current) newName = typed;
            _row = null;
        }

        return true;
    }

    private void Start(string id, string current)
    {
        _row = id;
        _text = current;
        _focus = true;
    }
}
