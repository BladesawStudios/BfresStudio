using System.Numerics;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;

namespace BfresStudio.Import;

/// <summary>Adds objects (shapes with their vertex buffers) to a model and deletes them.</summary>
/// <remarks>New objects go at the end of the model. A deleted one takes its vertex buffer with it when no other object draws from it.</remarks>
internal sealed class ObjectEdits(EditedFile edited)
{
    public FileChange Add(ModelDocument doc, AddShapes e)
    {
        ResModel model = edited.ModelAt(e.Model);
        if (e.Shapes.Count == 0) throw new InvalidOperationException("There is nothing to add.");
        if (model.Skeleton.Bones.Count == 0) throw new InvalidOperationException("The model has no bones, and every object needs one to ride.");
        List<int> order = edited.ShapeOrder(e.Model);
        ShapeBuilder builder = new(model, edited.File.Version.Major);
        int rigid = Math.Clamp(e.RigidBone, 0, model.Skeleton.Bones.Count - 1);

        List<(string Key, Shape Shape, VertexBuffer Buffer)> made = [];
        HashSet<string> taken = [.. model.Shapes.Keys];
        foreach (NewShape source in e.Shapes)
        {
            if (source.MaterialIndex < 0 || source.MaterialIndex >= model.Materials.Count) throw new InvalidOperationException($"{source.Name} names a material the model does not have.");
            string stem = source.Name.Trim().Length == 0 ? "Object" : source.Name.Trim(), key = stem;
            for (int n = 1; !taken.Add(key); n++) key = $"{stem}_{n}";
            made.Add(builder.Build(source, key, rigid, model.VertexBuffers.Count + made.Count));
        }

        return Append(doc, e.Model, model, made, order);
    }

    private static FileChange Append(ModelDocument doc, int index, ResModel model, List<(string Key, Shape Shape, VertexBuffer Buffer)> made, List<int> order)
    {
        int firstShape = model.Shapes.Count, firstBuffer = model.VertexBuffers.Count;
        uint total = model.TotalVertexCount;
        uint added = (uint)made.Sum(m => m.Buffer.VertexCount);
        Action reapply = () =>
        {
            foreach ((string key, Shape shape, VertexBuffer buffer) in made)
            {
                model.VertexBuffers.Add(buffer);
                model.Shapes.Add(key, shape);
                order.Add(-1);
            }

            model.TotalVertexCount = total + added;
        };
        reapply();
        Matrix4x4[] posed = BfresImporter.WorldMatrices(model.Skeleton);
        ModelData data = doc.Models[index];
        ModelData changed = data with { Shapes = [.. data.Shapes, .. made.Select(m => ShapeReader.Shape(model, m.Shape, posed))] };
        return new(doc with { Models = [.. doc.Models.Select((m, i) => i == index ? changed : m)] }, () =>
        {
            for (int i = made.Count - 1; i >= 0; i--)
            {
                model.Shapes.RemoveAt(firstShape + i);
                model.VertexBuffers.RemoveAt(firstBuffer + i);
                order.RemoveAt(order.Count - 1);
            }

            model.TotalVertexCount = total;
        }, reapply);
    }

    public FileChange Delete(ModelDocument doc, DeleteShape e)
    {
        ResModel model = edited.ModelAt(e.Model);
        if ((uint)e.Shape >= (uint)model.Shapes.Count) throw new InvalidOperationException("That object is not in the file.");
        List<int> order = edited.ShapeOrder(e.Model);
        HashSet<int> removed = edited.Removed(e.Model);
        string key = model.Shapes.Keys[e.Shape];
        Shape shape = model.Shapes.Values[e.Shape];
        ulong? hash = model.Shapes.HashOf(e.Shape);
        int original = order[e.Shape];
        int buffer = shape.VertexBufferIndex;
        VertexBuffer? orphan = null;
        uint total = model.TotalVertexCount;
        Action reapply = () =>
        {
            model.Shapes.RemoveAt(e.Shape);
            order.RemoveAt(e.Shape);
            if (original >= 0) removed.Add(original);
            // The vertex buffer goes with its last shape; the shapes after it in the buffer list move up one.
            if ((uint)buffer < (uint)model.VertexBuffers.Count && !model.Shapes.Values.Any(s => s.VertexBufferIndex == buffer))
            {
                orphan = model.VertexBuffers[buffer];
                model.VertexBuffers.RemoveAt(buffer);
                foreach (Shape other in model.Shapes.Values)
                    if (other.VertexBufferIndex > buffer) other.VertexBufferIndex--;
                model.TotalVertexCount = total >= orphan.VertexCount ? total - orphan.VertexCount : 0;
            }
        };
        reapply();
        ModelData data = doc.Models[e.Model];
        ModelData changed = data with { Shapes = [.. data.Shapes.Where((_, i) => i != e.Shape)] };
        return new(doc with { Models = [.. doc.Models.Select((m, i) => i == e.Model ? changed : m)] }, () =>
        {
            if (orphan is not null)
            {
                foreach (Shape other in model.Shapes.Values)
                    if (other.VertexBufferIndex >= buffer) other.VertexBufferIndex++;
                model.VertexBuffers.Insert(buffer, orphan);
                model.TotalVertexCount = total;
                orphan = null;
            }

            model.Shapes.Insert(e.Shape, key, shape, hash);
            order.Insert(e.Shape, original);
            if (original >= 0) removed.Remove(original);
        }, reapply);
    }
}
