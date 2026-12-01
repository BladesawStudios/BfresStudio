namespace BfresStudio.Import.Tests;

public sealed class SavedModelTests
{
    // A Breath of the Wild model (.sbfres) is Yaz0 packed on disk, so saving packs it again and opening it unpacks it.
    [Fact]
    public void ASavedSbfresIsYaz0PackedAndOpensAgain()
    {
        string folder = Path.Combine(Path.GetTempPath(), "bfres-sbfres-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "q.sbfres");
            File.WriteAllBytes(path, BfresImporterTests.TexturedQuad());
            ModelDocument document = BfresImporter.Read(File.ReadAllBytes(path), path);
            document = document.Editor!.Apply(document, new RenameMaterial(0, 0, "Mt_Saved"));
            ModelSaver.Save(document, path, []);
            Assert.True(Yaz0Sharp.Yaz0.IsCompressed(File.ReadAllBytes(path)));
            Assert.Equal("Mt_Saved", BfresImporter.Load(path, []).Models[0].Materials[0].Name);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void ASavedFileReadsBackAsEditedAndTheFirstOverwriteKeepsABackup()
    {
        string folder = Path.Combine(Path.GetTempPath(), "bfres-edit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "q.bfres");
            byte[] original = BfresImporterTests.TexturedQuad();
            File.WriteAllBytes(path, original);
            ModelDocument document = BfresImporter.Load(path, []);
            IModelEditor editor = document.Editor!;
            document = editor.Apply(document, new SetMaterialVisible(0, 0, false));
            document = editor.Apply(document, new RenameMaterial(0, 0, "Mt_Edited"));
            ModelSaver.Save(document, path, []);

            ModelDocument read = BfresImporter.Read(File.ReadAllBytes(path), path);
            Assert.False(read.Models[0].Materials[0].Visible);
            Assert.Equal("Mt_Edited", read.Models[0].Materials[0].Name);
            Assert.Equal(original, File.ReadAllBytes(path + ".bak"));

            document = editor.Apply(document, new SetBoneVisible(0, 0, false));
            ModelSaver.Save(document, path, []);
            Assert.Equal(original, File.ReadAllBytes(path + ".bak"));
            Assert.False(BfresImporter.Read(File.ReadAllBytes(path), path).Models[0].Skeleton[0].Visible);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    // A path inside a game dump (a folder with Pack/ZsDic.pack.zs) is never written.
    [Fact]
    public void AGameDumpIsNeverWritten()
    {
        string root = Path.Combine(Path.GetTempPath(), "dump-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "Pack"));
        Directory.CreateDirectory(Path.Combine(root, "Model"));
        File.WriteAllBytes(Path.Combine(root, "Pack", "ZsDic.pack.zs"), [0]);
        try
        {
            ModelDocument document = BfresImporter.Read(BfresImporterTests.Triangle(default), "t.bfres");
            string path = Path.Combine(root, "Model", "t.bfres");
            Assert.True(GameFolders.IsVanilla(path));
            Assert.Throws<InvalidOperationException>(() => ModelSaver.Save(document, path, []));
            Assert.False(File.Exists(path));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
