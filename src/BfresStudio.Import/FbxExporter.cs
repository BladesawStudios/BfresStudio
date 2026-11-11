using System.Globalization;
using System.Numerics;
using System.Text;

namespace BfresStudio.Import;

/// <summary>How a model is written to FBX.</summary>
/// <param name="Skeleton">Writes the bones as limb nodes and the skin weights as deformers, so the model can be posed in another tool; without it the meshes are plain objects in the bind pose.</param>
/// <param name="TextureFolder">The folder the picture files of the textures are (or will be) in, as the FBX should name them; null leaves the materials without textures.</param>
public sealed record FbxExportOptions(bool Skeleton = true, string? TextureFolder = null);

/// <summary>Writes one model of a document as an ASCII FBX 7.4 file: Y up, X right, front +Z, in metres, which is how <see cref="BfresStudio.Fbx.FbxImporter"/> reads a file back without any setting.</summary>
/// <remarks>
/// Every shape is a mesh with its vertices in model space as they stand in the bind pose, its triangles, normals and texture coordinates (V is turned over, as FBX measures it from the bottom). A shape's
/// material is its material of the model. With <see cref="FbxExportOptions.Skeleton"/> the bones are limb nodes with the same local transforms as the file and each shape has a skin whose clusters are
/// the bones that pull on it.
/// </remarks>
public static class FbxExporter
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static byte[] Write(ModelDocument document, int modelIndex, FbxExportOptions? options = null)
    {
        options ??= new FbxExportOptions();
        ModelData model = document.Models[modelIndex];
        IReadOnlyList<BoneData> bones = options.Skeleton ? model.Skeleton : [];
        Matrix4x4[] world = World(bones);
        long next = 1000;
        long Id() => ++next;

        long[] boneIds = [.. bones.Select(_ => Id())], boneAttributes = [.. bones.Select(_ => Id())];
        long[] materialIds = [.. model.Materials.Select(_ => Id())], shapeModels = [.. model.Shapes.Select(_ => Id())], geometries = [.. model.Shapes.Select(_ => Id())];
        long[] skins = [.. model.Shapes.Select(_ => Id())];
        List<(long Texture, long Video, int Material, string File)> pictures = [];
        if (options.TextureFolder is not null)
            for (int m = 0; m < model.Materials.Count; m++)
                if (AlbedoPicker.Pick(model.Materials[m]) is { } texture) pictures.Add((Id(), Id(), m, Path.Combine(options.TextureFolder, texture + ".png").Replace('\\', '/')));

        StringBuilder o = new();
        o.Append("; FBX 7.4.0 project file\n; Written by BfresStudio\n\n");
        o.Append("FBXHeaderExtension:  {\n\tFBXHeaderVersion: 1003\n\tFBXVersion: 7400\n\tCreator: \"BfresStudio\"\n}\n");
        o.Append("GlobalSettings:  {\n\tVersion: 1000\n\tProperties70:  {\n");
        o.Append("\t\tP: \"UpAxis\", \"int\", \"Integer\", \"\",1\n\t\tP: \"UpAxisSign\", \"int\", \"Integer\", \"\",1\n");
        o.Append("\t\tP: \"FrontAxis\", \"int\", \"Integer\", \"\",2\n\t\tP: \"FrontAxisSign\", \"int\", \"Integer\", \"\",1\n");
        o.Append("\t\tP: \"CoordAxis\", \"int\", \"Integer\", \"\",0\n\t\tP: \"CoordAxisSign\", \"int\", \"Integer\", \"\",1\n");
        o.Append("\t\tP: \"UnitScaleFactor\", \"double\", \"Number\", \"\",100\n\t}\n}\n\n");

        o.Append("Definitions:  {\n\tVersion: 100\n");
        o.Append($"\tObjectType: \"Model\" {{\n\t\tCount: {bones.Count + model.Shapes.Count}\n\t}}\n");
        o.Append($"\tObjectType: \"Geometry\" {{\n\t\tCount: {model.Shapes.Count}\n\t}}\n");
        o.Append($"\tObjectType: \"Material\" {{\n\t\tCount: {model.Materials.Count}\n\t}}\n}}\n\n");

        o.Append("Objects:  {\n");
        for (int s = 0; s < model.Shapes.Count; s++) Geometry(o, geometries[s], model.Shapes[s]);
        for (int s = 0; s < model.Shapes.Count; s++)
            o.Append($"\tModel: {shapeModels[s]}, \"Model::{Name(model.Shapes[s].Name)}\", \"Mesh\" {{\n\t\tVersion: 232\n\t\tProperties70:  {{\n\t\t\tP: \"InheritType\", \"enum\", \"\", \"\",1\n\t\t}}\n\t\tShading: T\n\t\tCulling: \"CullingOff\"\n\t}}\n");
        for (int b = 0; b < bones.Count; b++)
        {
            o.Append($"\tNodeAttribute: {boneAttributes[b]}, \"NodeAttribute::{Name(bones[b].Name)}\", \"LimbNode\" {{\n\t\tTypeFlags: \"Skeleton\"\n\t}}\n");
            BoneData bone = bones[b];
            o.Append($"\tModel: {boneIds[b]}, \"Model::{Name(bone.Name)}\", \"LimbNode\" {{\n\t\tVersion: 232\n\t\tProperties70:  {{\n\t\t\tP: \"InheritType\", \"enum\", \"\", \"\",1\n");
            o.Append($"\t\t\tP: \"Lcl Translation\", \"Lcl Translation\", \"\", \"A\",{Num(bone.Position.X)},{Num(bone.Position.Y)},{Num(bone.Position.Z)}\n");
            o.Append($"\t\t\tP: \"Lcl Rotation\", \"Lcl Rotation\", \"\", \"A\",{Num(bone.RotationDegrees.X)},{Num(bone.RotationDegrees.Y)},{Num(bone.RotationDegrees.Z)}\n");
            o.Append($"\t\t\tP: \"Lcl Scaling\", \"Lcl Scaling\", \"\", \"A\",{Num(bone.Scale.X)},{Num(bone.Scale.Y)},{Num(bone.Scale.Z)}\n");
            o.Append("\t\t}\n\t\tShading: T\n\t\tCulling: \"CullingOff\"\n\t}\n");
        }

        for (int m = 0; m < model.Materials.Count; m++)
            o.Append($"\tMaterial: {materialIds[m]}, \"Material::{Name(model.Materials[m].Name)}\", \"\" {{\n\t\tVersion: 102\n\t\tShadingModel: \"phong\"\n\t\tMultiLayer: 0\n\t\tProperties70:  {{\n\t\t\tP: \"DiffuseColor\", \"Color\", \"\", \"A\",0.8,0.8,0.8\n\t\t}}\n\t}}\n");
        foreach ((long texture, long video, int material, string file) in pictures)
        {
            o.Append($"\tVideo: {video}, \"Video::{Name(Path.GetFileNameWithoutExtension(file))}\", \"Clip\" {{\n\t\tType: \"Clip\"\n\t\tFileName: \"{file}\"\n\t\tRelativeFilename: \"{file}\"\n\t}}\n");
            o.Append($"\tTexture: {texture}, \"Texture::{Name(Path.GetFileNameWithoutExtension(file))}\", \"\" {{\n\t\tType: \"TextureVideoClip\"\n\t\tVersion: 202\n\t\tTextureName: \"Texture::{Name(Path.GetFileNameWithoutExtension(file))}\"\n\t\tFileName: \"{file}\"\n\t\tRelativeFilename: \"{file}\"\n\t}}\n");
        }

        if (options.Skeleton) Skins(o, model, bones, world, skins, boneIds, Id);
        o.Append("}\n\n");

        o.Append("Connections:  {\n");
        for (int s = 0; s < model.Shapes.Count; s++)
        {
            o.Append($"\tC: \"OO\",{shapeModels[s]},0\n\tC: \"OO\",{geometries[s]},{shapeModels[s]}\n");
            int material = model.Shapes[s].MaterialIndex;
            if (material >= 0 && material < materialIds.Length) o.Append($"\tC: \"OO\",{materialIds[material]},{shapeModels[s]}\n");
        }

        for (int b = 0; b < bones.Count; b++)
        {
            o.Append($"\tC: \"OO\",{boneIds[b]},{(bones[b].Parent >= 0 && bones[b].Parent < bones.Count ? boneIds[bones[b].Parent] : 0)}\n\tC: \"OO\",{boneAttributes[b]},{boneIds[b]}\n");
        }

        foreach ((long texture, long video, int material, _) in pictures)
            o.Append($"\tC: \"OO\",{video},{texture}\n\tC: \"OP\",{texture},{materialIds[material]}, \"DiffuseColor\"\n");
        if (options.Skeleton) SkinConnections(o, model, skins, geometries, boneIds);
        o.Append("}\n");
        return new UTF8Encoding(false).GetBytes(o.ToString());
    }

    private static void Geometry(StringBuilder o, long id, ShapeData shape)
    {
        int n = shape.VertexCount;
        o.Append($"\tGeometry: {id}, \"Geometry::{Name(shape.Name)}\", \"Mesh\" {{\n");
        o.Append($"\t\tVertices: *{n * 3} {{\n\t\t\ta: {Join(shape.Positions)}\n\t\t}}\n");
        // A polygon's last index is stored as its bitwise complement, which is how the file says where it ends.
        List<int> polygons = new(shape.Indices.Length);
        for (int i = 0; i + 2 < shape.Indices.Length; i += 3) polygons.AddRange([(int)shape.Indices[i], (int)shape.Indices[i + 1], ~(int)shape.Indices[i + 2]]);
        o.Append($"\t\tPolygonVertexIndex: *{polygons.Count} {{\n\t\t\ta: {string.Join(",", polygons)}\n\t\t}}\n\t\tGeometryVersion: 124\n");
        bool normals = shape.Normals.Length == n * 3 && shape.Normals.Any(v => v != 0f), uvs = shape.Uvs.Length == n * 2 && n > 0;
        if (normals) o.Append($"\t\tLayerElementNormal: 0 {{\n\t\t\tVersion: 101\n\t\t\tName: \"\"\n\t\t\tMappingInformationType: \"ByVertice\"\n\t\t\tReferenceInformationType: \"Direct\"\n\t\t\tNormals: *{n * 3} {{\n\t\t\t\ta: {Join(shape.Normals)}\n\t\t\t}}\n\t\t}}\n");
        if (uvs)
        {
            float[] flipped = new float[n * 2];
            for (int i = 0; i < n; i++) (flipped[i * 2], flipped[i * 2 + 1]) = (shape.Uvs[i * 2], 1f - shape.Uvs[i * 2 + 1]);
            o.Append($"\t\tLayerElementUV: 0 {{\n\t\t\tVersion: 101\n\t\t\tName: \"UVChannel_1\"\n\t\t\tMappingInformationType: \"ByVertice\"\n\t\t\tReferenceInformationType: \"Direct\"\n\t\t\tUV: *{n * 2} {{\n\t\t\t\ta: {Join(flipped)}\n\t\t\t}}\n\t\t}}\n");
        }

        o.Append("\t\tLayerElementMaterial: 0 {\n\t\t\tVersion: 101\n\t\t\tName: \"\"\n\t\t\tMappingInformationType: \"AllSame\"\n\t\t\tReferenceInformationType: \"IndexToDirect\"\n\t\t\tMaterials: *1 {\n\t\t\t\ta: 0\n\t\t\t}\n\t\t}\n");
        o.Append("\t\tLayer: 0 {\n\t\t\tVersion: 100\n");
        if (normals) o.Append("\t\t\tLayerElement:  {\n\t\t\t\tType: \"LayerElementNormal\"\n\t\t\t\tTypedIndex: 0\n\t\t\t}\n");
        o.Append("\t\t\tLayerElement:  {\n\t\t\t\tType: \"LayerElementMaterial\"\n\t\t\t\tTypedIndex: 0\n\t\t\t}\n");
        if (uvs) o.Append("\t\t\tLayerElement:  {\n\t\t\t\tType: \"LayerElementUV\"\n\t\t\t\tTypedIndex: 0\n\t\t\t}\n");
        o.Append("\t\t}\n\t}\n");
    }

    // A skin per shape with a cluster for each bone that pulls on it: the control points it moves and by how much, the mesh's bind matrix (identity: the vertices are already in model space) and the bone's.
    private static void Skins(StringBuilder o, ModelData model, IReadOnlyList<BoneData> bones, Matrix4x4[] world, long[] skins, long[] boneIds, Func<long> id)
    {
        for (int s = 0; s < model.Shapes.Count; s++)
        {
            SkinData? skin = model.Shapes[s].Skin;
            if (skin is null) continue;
            o.Append($"\tDeformer: {skins[s]}, \"Deformer::Skin_{Name(model.Shapes[s].Name)}\", \"Skin\" {{\n\t\tVersion: 101\n\t\tLink_DeformAcuracy: 50\n\t}}\n");
            Dictionary<int, (List<int> Points, List<float> Weights)> clusters = [];
            int n = model.Shapes[s].VertexCount;
            for (int v = 0; v < n; v++)
                for (int k = 0; k < skin.Influences; k++)
                {
                    float w = skin.Weights[v * skin.Influences + k];
                    int bone = skin.Bones[v * skin.Influences + k];
                    if (w <= 0f || bone < 0 || bone >= bones.Count) continue;
                    if (!clusters.TryGetValue(bone, out var c)) clusters[bone] = c = ([], []);
                    c.Points.Add(v);
                    c.Weights.Add(w);
                }

            foreach ((int bone, (List<int> points, List<float> weights)) in clusters.OrderBy(c => c.Key))
            {
                ClusterIds[(s, bone)] = id();
                o.Append($"\tDeformer: {ClusterIds[(s, bone)]}, \"SubDeformer::{Name(bones[bone].Name)}\", \"Cluster\" {{\n\t\tVersion: 100\n\t\tUserData: \"\", \"\"\n");
                o.Append($"\t\tIndexes: *{points.Count} {{\n\t\t\ta: {string.Join(",", points)}\n\t\t}}\n\t\tWeights: *{weights.Count} {{\n\t\t\ta: {Join(weights.ToArray())}\n\t\t}}\n");
                o.Append($"\t\tTransform: *16 {{\n\t\t\ta: {Matrix(Matrix4x4.Identity)}\n\t\t}}\n\t\tTransformLink: *16 {{\n\t\t\ta: {Matrix(world[bone])}\n\t\t}}\n\t}}\n");
            }
        }
    }

    // Cluster ids are made while the objects are written and read again for the connections, which come after them.
    [ThreadStatic] private static Dictionary<(int Shape, int Bone), long>? _clusterIds;

    private static Dictionary<(int Shape, int Bone), long> ClusterIds => _clusterIds ??= [];

    private static void SkinConnections(StringBuilder o, ModelData model, long[] skins, long[] geometries, long[] boneIds)
    {
        for (int s = 0; s < model.Shapes.Count; s++)
        {
            if (model.Shapes[s].Skin is null) continue;
            o.Append($"\tC: \"OO\",{skins[s]},{geometries[s]}\n");
            foreach (((int shape, int bone), long cluster) in ClusterIds.Where(c => c.Key.Shape == s).OrderBy(c => c.Key.Bone))
                o.Append($"\tC: \"OO\",{cluster},{skins[shape]}\n\tC: \"OO\",{boneIds[bone]},{cluster}\n");
        }

        ClusterIds.Clear();
    }

    // The bones' world matrices as the file's own rest pose composes them: scale, then X, Y, Z rotation, then translation, under the parent's.
    private static Matrix4x4[] World(IReadOnlyList<BoneData> bones)
    {
        Matrix4x4[] world = new Matrix4x4[bones.Count];
        bool[] done = new bool[bones.Count];
        Matrix4x4 Of(int i, int depth)
        {
            if (done[i]) return world[i];
            BoneData b = bones[i];
            Vector3 r = b.RotationDegrees * (MathF.PI / 180f);
            Matrix4x4 local = Matrix4x4.CreateScale(b.Scale) * Matrix4x4.CreateRotationX(r.X) * Matrix4x4.CreateRotationY(r.Y) * Matrix4x4.CreateRotationZ(r.Z) * Matrix4x4.CreateTranslation(b.Position);
            world[i] = b.Parent >= 0 && b.Parent < bones.Count && b.Parent != i && depth < bones.Count ? local * Of(b.Parent, depth + 1) : local;
            done[i] = true;
            return world[i];
        }

        for (int i = 0; i < bones.Count; i++) Of(i, 0);
        return world;
    }

    private static string Matrix(Matrix4x4 m) => string.Join(",", new[] { m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44 }.Select(Num));

    private static string Join(float[] values) => string.Join(",", values.Select(Num));

    private static string Num(float v) => float.IsFinite(v) ? v.ToString("R", Invariant) : "0";

    // Quotes and the separator FBX uses inside names are replaced, so a name cannot end the string it is in.
    private static string Name(string name) => name.Replace('"', '\'').Replace("::", "_");
}
