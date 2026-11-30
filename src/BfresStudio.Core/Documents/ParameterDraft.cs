namespace BfresStudio;

/// <summary>The shader parameter whose controls are in use: the shaded view shows its value at once, and it becomes one edit when the drag or the typing ends.</summary>
/// <remarks>One value is held at a time. It is dropped, unwritten, if the document is edited some other way or another file is opened meanwhile.</remarks>
public sealed class ParameterDraft(StudioState state)
{
    private SetMaterialSetting? _held;
    // The document the value was held against.
    private ModelDocument? _of;

    // The setting as its controls show it: the held value while it is this one's, else the material's own.
    public MaterialSetting Shown(MaterialSelection at, MaterialSetting current) =>
        _held is { } held && ReferenceEquals(state.Document, _of) && held.Model == at.Model && held.Material == at.Material && held.Setting.Name == current.Name ? held.Setting : current;

    public void Hold(MaterialSelection at, MaterialSetting changed)
    {
        if (state.Document is not { } document) return;
        (_held, _of) = (new SetMaterialSetting(at.Model, at.Material, false, changed), document);
        state.Shaded?.Preview(With(document, _held));
    }

    // Called once a frame, after the controls: with none of them in use, the held value is made an edit if it differs from the material's.
    public void Settle(bool inUse)
    {
        if (inUse || _held is not { } held) return;
        ModelDocument? of = _of;
        (_held, _of) = (null, null);
        if (of is null || !ReferenceEquals(state.Document, of)) return;
        // The view goes back to the document, which the edit then changes before anything is drawn.
        state.Shaded?.Preview(null);
        MaterialSetting? current = of.Models[held.Model].Materials[held.Material].Parameters?.FirstOrDefault(p => p.Name == held.Setting.Name);
        if (current is not null && !held.Setting.Holds(current)) state.Edit(held);
    }

    // The document with the one parameter as the change has it; nothing else is made anew.
    private static ModelDocument With(ModelDocument document, SetMaterialSetting change)
    {
        ModelData model = document.Models[change.Model];
        MaterialData material = model.Materials[change.Material];
        MaterialData changed = material with { Parameters = [.. (material.Parameters ?? []).Select(p => p.Name == change.Setting.Name ? change.Setting : p)] };
        ModelData next = model with { Materials = [.. model.Materials.Select((m, i) => i == change.Material ? changed : m)] };
        return document with { Models = [.. document.Models.Select((m, i) => i == change.Model ? next : m)] };
    }
}
