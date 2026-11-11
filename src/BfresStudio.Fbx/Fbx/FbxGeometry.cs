using System.Numerics;

namespace BfresStudio.Fbx;

/// <summary>A mesh as an FBX file stores it: control points, polygons over them, and layers of data that are mapped on in one of several ways.</summary>
/// <remarks>
/// <para>
/// Positions are the control points. Polygons are a list of control point numbers in which the last of each polygon is stored as its complement. A layer (normals, UV set, colours, materials) says how its
/// values are mapped (to each corner of each polygon, to each control point, to each polygon, or one for all) and whether they are given directly or through an index list.
/// </para>
/// <para>
/// Corner numbers count along the polygon list, so a layer mapped to corners is read at the corner's number; <see cref="Polygons"/> gives each polygon's first corner and its length.
/// </para>
/// </remarks>
internal sealed class FbxGeometry
{
    public sealed record Layer(string Mapping, string Reference, double[] Data, int[] Index, int Width)
    {
        // The values at a corner, a control point and a polygon, as the mapping chooses between them.
        public int Slot(int corner, int controlPoint, int polygon)
        {
            int at = Mapping switch
            {
                "ByPolygonVertex" => corner,
                "ByVertice" or "ByVertex" => controlPoint,
                "ByPolygon" => polygon,
                "AllSame" => 0,
                _ => -1,
            };
            if (at < 0) return -1;
            if (Reference == "IndexToDirect") return at < Index.Length ? Index[at] : -1;
            return at;
        }

        public bool Has(int slot) => slot >= 0 && (slot + 1) * Width <= Data.Length;

        public Vector3 Vec3(int slot) => new((float)Data[slot * Width], (float)Data[slot * Width + 1], (float)Data[slot * Width + 2]);

        public Vector2 Vec2(int slot) => new((float)Data[slot * Width], (float)Data[slot * Width + 1]);

        public Vector4 Vec4(int slot) => new((float)Data[slot * Width], (float)Data[slot * Width + 1], (float)Data[slot * Width + 2], Width > 3 ? (float)Data[slot * Width + 3] : 1f);
    }

    public FbxGeometry(FbxNode node)
    {
        double[] v = node.Child("Vertices")?.Doubles() ?? [];
        Positions = new Vector3[v.Length / 3];
        for (int i = 0; i < Positions.Length; i++) Positions[i] = new Vector3((float)v[i * 3], (float)v[i * 3 + 1], (float)v[i * 3 + 2]);

        Corners = node.Child("PolygonVertexIndex")?.Ints() ?? [];
        int first = 0;
        for (int c = 0; c < Corners.Length; c++)
            if (Corners[c] < 0)
            {
                Polygons.Add((first, c - first + 1));
                Corners[c] = ~Corners[c];
                first = c + 1;
            }

        Normals = ReadLayer(node, "LayerElementNormal", "Normals", "NormalsIndex", 3).FirstOrDefault();
        Tangents = ReadLayer(node, "LayerElementTangent", "Tangents", "TangentsIndex", 3).FirstOrDefault();
        Uvs = ReadLayer(node, "LayerElementUV", "UV", "UVIndex", 2);
        Colors = ReadLayer(node, "LayerElementColor", "Colors", "ColorIndex", 4).FirstOrDefault();
        Materials = ReadLayer(node, "LayerElementMaterial", "Materials", "Materials", 1).FirstOrDefault();
    }

    public Vector3[] Positions { get; }

    // The control point of each corner.
    public int[] Corners { get; }

    // The first corner and the number of corners of each polygon.
    public List<(int First, int Length)> Polygons { get; } = [];

    public Layer? Normals { get; }

    public Layer? Tangents { get; }

    public IReadOnlyList<Layer> Uvs { get; }

    public Layer? Colors { get; }

    public Layer? Materials { get; }

    // The material slot of a polygon: the layer's value, 0 when there is no layer.
    public int MaterialOf(int polygon, int firstCorner)
    {
        if (Materials is null) return 0;
        int slot = Materials.Mapping == "AllSame" ? 0 : Materials.Slot(firstCorner, Corners[firstCorner], polygon);
        return Materials.Has(slot) ? (int)Materials.Data[slot] : 0;
    }

    // Every layer of one element kind, in the order of the layer number the file gives them.
    private static List<Layer> ReadLayer(FbxNode geometry, string element, string dataName, string indexName, int width)
    {
        List<Layer> layers = [];
        foreach (FbxNode layer in geometry.ChildrenNamed(element).OrderBy(n => n.Long(0)))
        {
            double[] data = layer.Child(dataName)?.Doubles() ?? [];
            int[] index = element == "LayerElementMaterial" ? [] : layer.Child(indexName)?.Ints() ?? [];
            string reference = layer.Child("ReferenceInformationType")?.String(0) ?? "Direct";
            if (index.Length == 0 && reference == "IndexToDirect") reference = "Direct";
            layers.Add(new Layer(layer.Child("MappingInformationType")?.String(0) ?? "ByPolygonVertex", reference, data, index, width));
        }
        return layers;
    }
}
