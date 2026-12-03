using System.Numerics;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;

namespace BfresStudio.Import;

/// <summary>Makes the detail levels of a model's objects again, in the objects as they stand.</summary>
/// <remarks>
/// The top level is kept as it is drawn. Every object's vertex buffer is laid out again for the new levels, as for an object that is added, and its meshes and the boxes and radii the file states for
/// them are replaced. A level's box is the top level's, which holds all of its vertices, since a level only uses the vertices of the one above it.
/// </remarks>
internal sealed class LevelEdits(EditedFile edited)
{
    private sealed record Saved(Shape Shape, VertexBuffer Buffer, List<Mesh> Meshes, List<Bounding> Boxes, List<float> Radii, byte[][] Streams, uint Vertices);

    public FileChange Regenerate(ModelDocument doc, RegenerateLevels e)
    {
        ResModel model = edited.ModelAt(e.Model);
        ModelData data = doc.Models[e.Model];
        HashSet<int>? wanted = e.Shapes is null ? null : [.. e.Shapes];
        if (wanted is not null && wanted.Any(s => (uint)s >= (uint)model.Shapes.Count)) throw new InvalidOperationException("That object is not in the file.");
        if (e.Count is < 0 or > DetailLevels.MostLevels) throw new InvalidOperationException($"Detail levels go from 0 to {DetailLevels.MostLevels}.");
        List<(int Index, Saved Before, Action Apply)> work = [];
        for (int i = 0; i < model.Shapes.Count; i++)
        {
            if (wanted is not null && !wanted.Contains(i)) continue;
            Shape shape = model.Shapes.Values[i];
            if (shape.Cluster is not null || shape.Meshes.Count == 0 || shape.VertexBufferIndex >= model.VertexBuffers.Count) continue;
            if (model.Shapes.Values.Count(s => s.VertexBufferIndex == shape.VertexBufferIndex) > 1) continue;
            ShapeData shown = data.Shapes[i];
            if (shown.Indices.Length < 3) continue;
            VertexBuffer buffer = model.VertexBuffers[shape.VertexBufferIndex];
            ShapeLevels levels = ShapeLevels.Of(new SurfaceVertices(shown.Positions, shown.Normals, shown.Uvs, Skin(shown, data)), shown.Indices, DetailLevels.For(shown, data, e.Count));
            Saved before = Snapshot(shape, buffer);
            work.Add((i, before, () => Put(shape, buffer, levels, before)));
        }

        if (work.Count == 0) throw new InvalidOperationException("None of the objects can have their detail levels made again.");
        uint total = model.TotalVertexCount;
        foreach (var (_, _, apply) in work) apply();
        uint now = (uint)work.Sum(w => w.Before.Buffer.VertexCount), was = (uint)work.Sum(w => w.Before.Vertices);
        model.TotalVertexCount = total - was + now;
        Matrix4x4[] posed = BfresImporter.WorldMatrices(model.Skeleton);
        Dictionary<int, ShapeData> read = work.ToDictionary(w => w.Index, w => ShapeReader.Shape(model, w.Before.Shape, posed));
        ModelData changed = data with { Shapes = [.. data.Shapes.Select((s, i) => read.GetValueOrDefault(i, s))] };
        // What each shape and buffer held once made, so a redo puts the same back.
        Saved[] after = [.. work.Select(w => Snapshot(w.Before.Shape, w.Before.Buffer))];
        return new(doc with { Models = [.. doc.Models.Select((m, i) => i == e.Model ? changed : m)] }, () =>
        {
            foreach (var (_, before, _) in work) Restore(before);
            model.TotalVertexCount = total;
        }, () =>
        {
            foreach (Saved kept in after) Restore(kept);

            model.TotalVertexCount = total - was + now;
        });
    }

    private static Saved Snapshot(Shape shape, VertexBuffer buffer) =>
        new(shape, buffer, [.. shape.Meshes], [.. shape.SubMeshBoundings], [.. shape.Radii], [.. buffer.Streams.Select(s => s.Data.ToArray())], buffer.VertexCount);

    private static void Put(Shape shape, VertexBuffer buffer, ShapeLevels levels, Saved before)
    {
        levels.Arrange(buffer);
        buffer.VertexCount = (uint)levels.Vertices.Count;
        shape.Meshes = [.. Enumerable.Range(0, levels.Count).Select(levels.Mesh)];
        if (before.Boxes.Count > 0) shape.SubMeshBoundings = [.. Enumerable.Repeat(before.Boxes[0], levels.Count * 2)];
        if (before.Radii.Count > 0) shape.Radii = [.. Enumerable.Repeat(before.Radii[0], levels.Count)];
    }

    private static void Restore(Saved before)
    {
        before.Shape.Meshes = [.. before.Meshes];
        before.Shape.SubMeshBoundings = [.. before.Boxes];
        before.Shape.Radii = [.. before.Radii];
        for (int s = 0; s < before.Streams.Length; s++) before.Buffer.Streams[s].Data = before.Streams[s];
        before.Buffer.VertexCount = before.Vertices;
    }

    private static NewSkin? Skin(ShapeData shape, ModelData model) =>
        shape.Skin is { } skin && skin.Influences > 0 ? new NewSkin([.. model.Skeleton.Select(b => b.Name)], skin.Influences, skin.Bones, skin.Weights) : null;
}
