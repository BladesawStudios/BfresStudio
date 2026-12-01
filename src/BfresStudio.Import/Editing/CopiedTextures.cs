namespace BfresStudio.Import;

/// <summary>Gives a document the textures a copied material names that it does not list.</summary>
/// <remarks>
/// Those the edited file reads as it is are listed as reopening it would. Those only the model copied from has are added as game textures, which in BotW the save writes into the edited model's texture
/// file.
/// </remarks>
internal sealed class CopiedTextures(TextureEdits textures, TextureFinder? find)
{
    // The change that put the material in, with its textures brought along. A refusal reverts the change.
    public FileChange With(FileChange change, MaterialData material, string copiedFrom)
    {
        ModelDocument doc = change.After;
        HashSet<string> listed = [.. doc.Textures.Select(t => t.Name)];
        HashSet<string> wanted = [.. material.Textures.Select(t => t.Texture).Where(t => t.Length > 0 && !t.Equals("dummy", StringComparison.OrdinalIgnoreCase) && !listed.Contains(t))];
        if (wanted.Count == 0 || find is null) return change;
        List<FileChange> added = [];
        void RevertAll()
        {
            for (int i = added.Count - 1; i >= 0; i--) added[i].Revert();
            change.Revert();
        }

        try
        {
            FoundTextures found = find(doc.Path, copiedFrom, wanted);
            doc = Listing(doc, found, listed);
            foreach ((string name, byte[] bntx) in found.Brought)
            {
                FileChange one = textures.AddFromGame(doc, new AddGameTexture(name, bntx, InTextureFile: true));
                added.Add(one);
                doc = one.After;
            }
        }
        catch
        {
            RevertAll();
            throw;
        }

        return new(doc, RevertAll, () =>
        {
            change.Reapply();
            foreach (FileChange one in added) one.Reapply();
        });
    }

    private static ModelDocument Listing(ModelDocument doc, FoundTextures found, HashSet<string> listed)
    {
        TextureInfo[] infos = [.. found.Infos.Where(t => !listed.Contains(t.Name)).DistinctBy(t => t.Name)];
        if (infos.Length == 0) return doc;
        HashSet<string> names = [.. infos.Select(t => t.Name)];
        return doc with
        {
            Textures = [.. doc.Textures, .. infos],
            Images = [.. doc.Images ?? [], .. found.Images.Where(i => names.Contains(i.Name)).DistinctBy(i => i.Name)],
        };
    }
}
