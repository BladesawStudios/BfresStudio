namespace BfresStudio;

/// <summary>The shader parameter or render info whose controls are in use: they show its value at once, and it becomes one edit when the drag or the typing ends.</summary>
/// <remarks>
/// One value is held at a time, so taking up another setting makes the held one an edit first. The shaded view shows a held parameter before it is an edit. The value is dropped, unwritten, if the document
/// is edited some other way or another file is opened meanwhile.
/// </remarks>
public sealed class SettingDraft(StudioState state)
{
    private SetMaterialSetting? _held;
    private ModelDocument? _of;

    // The held value while its controls are in use, else the material's.
    public MaterialSetting Shown(MaterialSelection at, bool renderInfo, MaterialSetting current) =>
        _held is { } held && ReferenceEquals(state.Document, _of) && IsOf(held, at, renderInfo, current.Name) ? held.Setting : current;

    public void Hold(MaterialSelection at, bool renderInfo, MaterialSetting changed)
    {
        // Tab moves between settings with no idle frame in between.
        if (_held is { } held && !IsOf(held, at, renderInfo, changed.Name)) Commit();
        if (state.Document is not { } document) return;
        (_held, _of) = (new SetMaterialSetting(at.Model, at.Material, renderInfo, changed), document);
        if (!renderInfo) state.Shaded?.Preview(With(document, _held));
    }

    // Called once a frame after the controls. With none in use, the held value becomes an edit.
    public void Settle(bool inUse)
    {
        if (!inUse) Commit();
    }

    private void Commit()
    {
        if (_held is not { } held) return;
        ModelDocument? of = _of;
        (_held, _of) = (null, null);
        if (of is null || !ReferenceEquals(state.Document, of)) return;
        // The view returns to the document, which the edit changes before anything draws.
        if (!held.RenderInfo) state.Shaded?.Preview(null);
        MaterialData material = of.Models[held.Model].Materials[held.Material];
        MaterialSetting? current = (held.RenderInfo ? material.RenderInfos : material.Parameters)?.FirstOrDefault(s => s.Name == held.Setting.Name);
        if (current is not null && !held.Setting.Holds(current)) state.Edit(held);
    }

    private static bool IsOf(SetMaterialSetting held, MaterialSelection at, bool renderInfo, string name) =>
        held.Model == at.Model && held.Material == at.Material && held.RenderInfo == renderInfo && held.Setting.Name == name;

    private static ModelDocument With(ModelDocument document, SetMaterialSetting change)
    {
        ModelData model = document.Models[change.Model];
        MaterialData material = model.Materials[change.Material];
        MaterialData changed = material with { Parameters = [.. (material.Parameters ?? []).Select(p => p.Name == change.Setting.Name ? change.Setting : p)] };
        ModelData next = model with { Materials = [.. model.Materials.Select((m, i) => i == change.Material ? changed : m)] };
        return document with { Models = [.. document.Models.Select((m, i) => i == change.Model ? next : m)] };
    }
}
