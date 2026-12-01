using BfresStudio.Import;
using NativeFileDialogSharp;

namespace BfresStudio;

/// <summary>Asks for picture files or the game's own texture files and adds their textures to the open file.</summary>
/// <remarks>
/// Everything picked at once is one edit, so a single undo takes it all back. A picture is stored as the game would store a texture of its name; a name the file already has is given a number. A BNTX of the
/// game is copied as it is and a TXTG is decoded and encoded again as the rules say, a name the file already has being skipped. The game's textures are not written out again on save unless their format is changed.
/// </remarks>
internal sealed class TextureAdding(StudioState state)
{
    public void AddPictures()
    {
        if (state.Document is not { Editor: not null } document) return;
        if (state.Game is not { } game)
        {
            state.Message = "The game of this file is not known; pick one under General > File > Game Profile.";
            return;
        }

        DialogResult result = Dialog.FileOpenMultiple("png,jpg,jpeg,tga,bmp", Path.GetDirectoryName(document.Path));
        if (!result.IsOk || result.Paths.Count == 0) return;
        List<ModelEdit> edits = [];
        HashSet<string> taken = [.. document.Textures.Select(t => t.Name)];
        try
        {
            foreach (string path in result.Paths)
            {
                LoadedPicture picture = TextureBaker.Read(path);
                string stem = Path.GetFileNameWithoutExtension(path), name = stem;
                for (int n = 2; !taken.Add(name); n++) name = $"{stem}_{n}";
                edits.Add(new AddTexture(name, picture.Width, picture.Height, picture.Rgba, PlanFor(game, name, picture)));
            }

            Add(edits);
            if (state.Message is null) state.Message = $"Added {edits.Count} texture{(edits.Count == 1 ? "" : "s")} as {GameProfiles.Name(game)} would store them. Plug them into materials on the Materials tab.";
        }
        catch (Exception e) when (e is InvalidDataException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            state.Message = e.Message;
        }
    }

    public void AddGameFiles()
    {
        if (state.Document is not { Editor: not null } document) return;
        DialogResult result = Dialog.FileOpenMultiple("bntx,txtg,zs", Path.GetDirectoryName(document.Path));
        if (!result.IsOk) return;
        List<ModelEdit> edits = [];
        HashSet<string> taken = [.. document.Textures.Where(t => !t.Shared).Select(t => t.Name)];
        int skipped = 0;
        try
        {
            foreach (string path in result.Paths) skipped += Read(path, edits, taken);
            if (edits.Count == 0)
            {
                state.Message = skipped > 0 ? "Every texture in those files is already in this file." : "Those files hold no textures.";
                return;
            }

            Add(edits);
            if (state.Message is null) state.Message = $"Added {edits.Count} texture{(edits.Count == 1 ? "" : "s")} from the game's files" + (skipped == 0 ? "." : $"; skipped {skipped} already in the file.");
        }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            state.Message = e.Message;
        }
    }

    // Adds the edits that take in the textures of one file of the game; returns how many were skipped for their names.
    private int Read(string path, List<ModelEdit> edits, HashSet<string> taken)
    {
        int skipped = 0;
        (List<(string Name, byte[] Bntx)> bntx, List<(string Name, LoadedPicture Picture)> pictures) = TextureBaker.ReadGameFile(path, state.Settings.RomfsPaths);
        foreach ((string name, byte[] bytes) in bntx)
            if (taken.Add(name)) edits.Add(new AddGameTexture(name, bytes)); else skipped++;
        foreach ((string name, LoadedPicture picture) in pictures)
        {
            if (state.Game is not { } game) throw new InvalidOperationException("The game of this file is not known; pick one under General > File > Game Profile.");
            if (taken.Add(name)) edits.Add(new AddTexture(name, picture.Width, picture.Height, picture.Rgba, PlanFor(game, name, picture), WriteGameFile: false)); else skipped++;
        }

        return skipped;
    }

    private void Add(List<ModelEdit> edits) => state.Edit(edits.Count == 1 ? edits[0] : new Batch($"Add {edits.Count} Textures", edits));

    // The plan for a picture: how the game would store a texture of this name, from its size and pixels.
    private TexturePlan PlanFor(TextureGame game, string name, LoadedPicture picture) =>
        TextureRules.Plan(game, name, picture.Width, picture.Height, PictureTraitsReader.Measure(picture.Rgba, picture.Width, picture.Height), state.TextureQualitySteps);
}
