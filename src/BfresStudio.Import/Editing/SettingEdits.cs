using BfresSharp.Model;
using static BfresStudio.Import.DocumentChanges;
using Material = BfresSharp.Model.Material.Material;

namespace BfresStudio.Import;

/// <summary>Changes a material's shader parameters, render info and shader options.</summary>
/// <remarks><see cref="MaterialSettings"/> changes the file; the document's material is then read from it again.</remarks>
internal sealed class SettingEdits(EditedFile edited)
{
    public FileChange Set(ModelDocument doc, SetMaterialSetting e)
    {
        Material material = MaterialAt(e.Model, e.Material);
        Action<bool> swap = e.RenderInfo ? MaterialSettings.ChangeRenderInfo(material, e.Setting, edited.Names) : MaterialSettings.ChangeParameter(material, e.Setting, edited.Names);
        return Changed(doc, e.Model, e.Material, material, [swap]);
    }

    // Every change is prepared before the first is made, so a change that is refused leaves the material as it was.
    public FileChange SetShader(ModelDocument doc, SetShaderSettings e)
    {
        Material material = MaterialAt(e.Model, e.Material);
        if (e.Changes.Count == 0) throw new InvalidOperationException("Nothing to change.");
        Action<bool>[] swaps = [.. e.Changes.Select(c => c.RenderInfo ? MaterialSettings.ChangeWord(material, c.Name, c.Value, edited.Names) : MaterialSettings.ChangeOption(material, c.Name, c.Value, edited.Names))];
        return Changed(doc, e.Model, e.Material, material, swaps);
    }

    private Material MaterialAt(int model, int material)
    {
        ResModel found = edited.ModelAt(model);
        return (uint)material < (uint)found.Materials.Count ? found.Materials.Values[material] : throw new InvalidOperationException("That material is not in the file.");
    }

    // The changes are made, and the document's material is read again from the file, under the name and source it had.
    private FileChange Changed(ModelDocument doc, int model, int index, Material material, Action<bool>[] swaps)
    {
        Action reapply = () => { foreach (Action<bool> swap in swaps) swap(true); };
        reapply();
        ModelDocument next = ReplaceMaterial(doc, model, index, was => BfresImporter.Material(material, edited.Names) with { Name = was.Name, Source = was.Source });
        return new(next, () => { for (int i = swaps.Length - 1; i >= 0; i--) swaps[i](false); }, reapply);
    }
}
