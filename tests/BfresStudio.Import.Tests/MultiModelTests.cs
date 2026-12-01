namespace BfresStudio.Import.Tests;

// These read a real Breath of the Wild file of two models, so they run only when BFRESSTUDIO_BOTW_ROMFS names that game's romfs folder.
public sealed class MultiModelTests
{
    private static ModelDocument? Bass()
    {
        string? romfs = Environment.GetEnvironmentVariable("BFRESSTUDIO_BOTW_ROMFS");
        string file = romfs is null ? "" : Path.Combine(romfs, "Model", "Animal_Bass.sbfres");
        return File.Exists(file) ? BfresImporter.Load(file, [romfs!]) : null;
    }

    private static ImportedMesh Renamed(ImportedMesh mesh, string name) => new()
    {
        Name = name, MaterialIndex = mesh.MaterialIndex, Positions = mesh.Positions, Normals = mesh.Normals, Uvs = mesh.Uvs, Colors = mesh.Colors,
        Influences = mesh.Influences, BoneIndices = mesh.BoneIndices, Weights = mesh.Weights, RigidBone = mesh.RigidBone, Indices = mesh.Indices,
    };

    [Fact]
    public void EachModelOfAFileExportsAndReadsBackAsItself()
    {
        if (Bass() is not { } document) return;
        Assert.Equal(2, document.Models.Count);
        for (int i = 0; i < document.Models.Count; i++)
        {
            byte[] glb = GltfExporter.Write(document, i, [], textures: false).Bytes;
            ImportedModel read = GltfModelReader.Read(glb, "back.glb");
            Assert.Equal(i, ModelMatch.Best(document, read, 1 - i));
            Assert.Equal(i, GltfImporter.ModelOf(glb, "back.glb", document, 1 - i));
            ImportMatch match = ImportMatch.Of(document.Models[i], ModelSources.Exported(document, i), read);
            Assert.True(match.Skeleton);
            Assert.Equal(document.Models[i].Shapes.Count, match.Kept.Count);
        }
    }

    [Fact]
    public void ObjectsImportedIntoTheSecondModelAreSavedThere()
    {
        if (Bass() is not { } document) return;
        ImportedModel read = GltfModelReader.Read(GltfExporter.Write(document, 1, [], textures: false).Bytes, "back.glb");
        IModelEditor editor = document.Editor!;
        ImportedModel added = new() { Name = read.Name, Bones = read.Bones, Meshes = [Renamed(read.Meshes[0], "Added")], Materials = read.Materials, Notes = [] };
        editor.Apply(document, ModelImport.ToEdit(document.Models[1], 1, added, [0], [0], true, 0));
        ModelDocument back = BfresImporter.Read(editor.Write(), document.Path);
        Assert.Equal(document.Models[0].Shapes.Select(s => s.Name), back.Models[0].Shapes.Select(s => s.Name));
        Assert.Equal(document.Models[1].Shapes.Select(s => s.Name).Append("Added"), back.Models[1].Shapes.Select(s => s.Name));
    }
}
