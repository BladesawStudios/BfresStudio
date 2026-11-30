using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The controls of one shader parameter or render info that holds numbers or switches: colour fields, drag fields, check boxes, or a texture matrix's rows.</summary>
/// <remarks>Each returns the setting as the controls have it this frame, or null while they leave it as it was given. Nothing is edited here; <see cref="SettingDraft"/> says when a change is finished.</remarks>
internal static class SettingFields
{
    private const float RightInset = 8f;
    private const int PerRow = 4;

    public static MaterialSetting? Draw(MaterialSetting setting)
    {
        double[] values = [.. setting.Numbers];
        bool changed = setting.IsColour ? Colour(setting, values) : setting.Kind == MaterialSettingKind.TextureMatrix ? Matrix(setting, values) : Rows(setting, values);
        return changed ? setting with { Numbers = values } : null;
    }

    private static bool Colour(MaterialSetting setting, double[] values)
    {
        SettingRow.Above(setting.Name);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - RightInset);
        const ImGuiColorEditFlags Flags = ImGuiColorEditFlags.Float | ImGuiColorEditFlags.HDR | ImGuiColorEditFlags.AlphaPreviewHalf;
        if (values.Length == 3)
        {
            Vector3 three = new((float)values[0], (float)values[1], (float)values[2]);
            if (!ImGui.ColorEdit3("##colour", ref three, Flags)) return false;
            (values[0], values[1], values[2]) = (three.X, three.Y, three.Z);
            return true;
        }

        Vector4 four = new((float)values[0], (float)values[1], (float)values[2], (float)values[3]);
        if (!ImGui.ColorEdit4("##colour", ref four, Flags)) return false;
        (values[0], values[1], values[2], values[3]) = (four.X, four.Y, four.Z, four.W);
        return true;
    }

    // A texture matrix has a row for each of its parts, under its name.
    private static bool Matrix(MaterialSetting setting, double[] values)
    {
        bool changed = false;
        SettingRow.Above(setting.Name);
        for (int i = 0; i < setting.Shown; i++)
        {
            Props.Row("  " + setting.Label(i));
            ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - RightInset);
            changed |= Number(i, i == 0 ? MaterialSettingKind.Int : MaterialSettingKind.Float, values);
        }

        return changed;
    }

    // One value sits beside the name. More go below it, up to four to a row.
    private static bool Rows(MaterialSetting setting, double[] values)
    {
        bool changed = false;
        if (values.Length == 1) SettingRow.Beside(setting.Name);
        else SettingRow.Above(setting.Name);
        for (int from = 0; from < values.Length; from += PerRow)
        {
            int across = Math.Min(PerRow, values.Length - from);
            float spacing = ImGui.GetStyle().ItemInnerSpacing.X, width = MathF.Floor((ImGui.GetContentRegionAvail().X - RightInset - spacing * (across - 1)) / across);
            for (int i = from; i < from + across; i++)
            {
                if (i > from) ImGui.SameLine(0f, spacing);
                ImGui.SetNextItemWidth(width);
                changed |= Number(i, setting.Kind, values);
                if (values.Length > 1 && ImGui.IsItemHovered()) ImGui.SetTooltip(setting.Label(i));
            }
        }

        return changed;
    }

    private static bool Number(int at, MaterialSettingKind kind, double[] values)
    {
        ImGui.PushID(at);
        bool changed = false;
        if (kind == MaterialSettingKind.Bool)
        {
            bool on = values[at] != 0;
            if (changed = ImGui.Checkbox("##on", ref on)) values[at] = on ? 1 : 0;
        }
        else if (kind == MaterialSettingKind.Float)
        {
            float value = (float)values[at];
            if (changed = ImGui.DragFloat("##value", ref value, MathF.Max(0.005f, MathF.Abs(value) * 0.01f), 0f, 0f, "%.6g")) values[at] = value;
        }
        else if (values[at] is >= int.MinValue and <= int.MaxValue)
        {
            int value = (int)values[at], least = kind == MaterialSettingKind.UInt ? 0 : int.MinValue;
            if (changed = ImGui.DragInt("##value", ref value, 0.2f, least, int.MaxValue)) values[at] = value;
        }
        else
        {
            double value = values[at];
            if (changed = ImGui.InputDouble("##value", ref value, 0, 0, "%.0f")) values[at] = Math.Clamp(Math.Round(value), 0, uint.MaxValue);
        }

        ImGui.PopID();
        return changed;
    }
}
