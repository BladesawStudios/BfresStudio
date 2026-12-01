using BfresSharp;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;
using Material = BfresSharp.Model.Material.Material;

namespace BfresStudio.Import;

/// <summary>The file being edited, and where its objects and materials stood when it was opened.</summary>
/// <remarks>
/// The classes that make the edits share one of these. A model's positions are kept from the first edit that moves one: each entry holds the position it had in the opened file, or -1 for one that was
/// not in it.
/// </remarks>
internal sealed class EditedFile(ResFile file, IReadOnlyDictionary<ulong, string>? names)
{
    private readonly Dictionary<int, List<int>> _shapes = [], _materials = [];
    private readonly Dictionary<int, HashSet<int>> _removed = [];

    public ResFile File => file;

    public IReadOnlyDictionary<ulong, string>? Names => names;

    public ResModel ModelAt(int index) => (uint)index < (uint)file.Models.Count ? file.Models.Values[index] : throw new InvalidOperationException("That model is not in the file.");

    public Material MaterialAt(int model, int material)
    {
        ResModel found = ModelAt(model);
        return (uint)material < (uint)found.Materials.Count ? found.Materials.Values[material] : throw new InvalidOperationException("That material is not in the file.");
    }

    public Shape ShapeAt(int model, int shape)
    {
        ResModel found = ModelAt(model);
        return (uint)shape < (uint)found.Shapes.Count ? found.Shapes.Values[shape] : throw new InvalidOperationException("That object is not in the file.");
    }

    public List<int> ShapeOrder(int model) => Order(_shapes, model, ModelAt(model).Shapes.Count);

    public List<int> MaterialOrder(int model) => Order(_materials, model, ModelAt(model).Materials.Count);

    public List<int>? KeptMaterialOrder(int model) => _materials.GetValueOrDefault(model);

    public HashSet<int> Removed(int model) => _removed.TryGetValue(model, out HashSet<int>? set) ? set : _removed[model] = [];

    public IReadOnlySet<int> RemovedShapes(int model) => _removed.TryGetValue(model, out HashSet<int>? set) ? set : new HashSet<int>();

    public int OriginalMaterial(int model, int index) => _materials.TryGetValue(model, out List<int>? order) && (uint)index < (uint)order.Count ? order[index] : index;

    private static List<int> Order(Dictionary<int, List<int>> orders, int model, int count) => orders.TryGetValue(model, out List<int>? order) ? order : orders[model] = [.. Enumerable.Range(0, count)];
}
