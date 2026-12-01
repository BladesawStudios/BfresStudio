using BfresStudio.Import;
using NativeFileDialogSharp;

namespace BfresStudio;

/// <summary>Asks for picture files or the game's own texture files, and adds their textures to the open file or puts one in the place of another.</summary>
/// <remarks>
/// Everything picked at once is one edit, so a single undo takes it all back. A picture is stored as the game would store a texture of its name; a name the file already has is given a number. A BNTX of the
/// game is copied as it is and a TXTG is decoded and encoded again as the rules say; a name the file already has is left alone, and the user is told. A texture that replaces another keeps its format where a
/// picture can be stored in it. Breath of the Wild's textures go in the model's texture file; the other games' textures copied from their own files are not written out again unless changed.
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
                edits.Add(new AddTexture(name, picture.Width, picture.Height, picture.Rgba, PlanFor(game, name, picture), InTextureFile: game == TextureGame.Botw));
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
        HashSet<string> had = [.. document.Textures.Select(t => t.Name)], added = [];
        List<string> there = [];
        try
        {
            foreach (string path in result.Paths) Read(path, edits, name =>
            {
                if (had.Contains(name)) there.Add(name);
                return !had.Contains(name) && added.Add(name);
            });
            if (edits.Count > 0)
            {
                Add(edits);
                if (state.Message is null) state.Message = $"Added {edits.Count} texture{(edits.Count == 1 ? "" : "s")} from the game's files.";
            }
            else state.Message = there.Count > 0 ? "Nothing was added." : "Those files hold no textures.";

            if (there.Count > 0) state.Notices.Show(AlreadyThere([.. there.Distinct()]));
        }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            state.Message = e.Message;
        }
    }

    public void Replace(string name)
    {
        if (state.Document is not { Editor: not null } document || document.Textures.FirstOrDefault(t => t.Name == name) is not { } texture) return;
        if (state.Game is not { } game)
        {
            state.Message = "The game of this file is not known; pick one under General > File > Game Profile.";
            return;
        }

        DialogResult result = Dialog.FileOpen("png,jpg,jpeg,tga,bmp", Path.GetDirectoryName(document.Path));
        if (!result.IsOk) return;
        try
        {
            LoadedPicture picture = TextureBaker.Read(result.Path);
            PictureTraits traits = PictureTraitsReader.Measure(picture.Rgba, picture.Width, picture.Height);
            TexturePlan plan = FormatChoices.Keep(PlanFor(game, name, picture), texture.Layout, game, name, traits);
            state.Edit(new ReplaceTexture(name, picture.Width, picture.Height, picture.Rgba, plan));
            if (state.Message is null) state.Message = $"Replaced {name}: {plan.Width} x {plan.Height} {plan.Target.Family}, {plan.Mips} mip level{(plan.Mips == 1 ? "" : "s")}. Save to write it.";
        }
        catch (Exception e) when (e is InvalidDataException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            state.Message = e.Message;
        }
    }

    // What is said of textures that were picked to be added and are in the file already.
    private static Notice AlreadyThere(IReadOnlyList<string> names)
    {
        bool one = names.Count == 1;
        string listed = string.Join(", ", names.Take(3)) + (names.Count > 3 ? $" and {names.Count - 3} more" : "");
        return new Notice(one ? "That already exists!" : "Those already exist!",
            $"{listed} {(one ? "is already a texture" : "are already textures")} of this file, so {(one ? "it was" : "they were")} not added. To change {(one ? "it" : "one")}, pick it in the Textures tab and press Replace Selected.");
    }

    // Adds the edits that take in the textures of one file of the game that are wanted by their names.
    private void Read(string path, List<ModelEdit> edits, Func<string, bool> wanted)
    {
        bool outside = state.Game == TextureGame.Botw;
        (List<(string Name, byte[] Bntx)> bntx, List<(string Name, LoadedPicture Picture)> pictures) = TextureBaker.ReadGameFile(path, state.Settings.RomfsPaths);
        foreach ((string name, byte[] bytes) in bntx)
            if (wanted(name)) edits.Add(new AddGameTexture(name, bytes, outside));
        foreach ((string name, LoadedPicture picture) in pictures)
        {
            if (state.Game is not { } game) throw new InvalidOperationException("The game of this file is not known; pick one under General > File > Game Profile.");
            if (wanted(name)) edits.Add(new AddTexture(name, picture.Width, picture.Height, picture.Rgba, PlanFor(game, name, picture), WriteGameFile: false, InTextureFile: outside));
        }
    }

    private void Add(List<ModelEdit> edits) => state.Edit(edits.Count == 1 ? edits[0] : new Batch($"Add {edits.Count} Textures", edits));

    // The plan for a picture: how the game would store a texture of this name, from its size and pixels.
    private TexturePlan PlanFor(TextureGame game, string name, LoadedPicture picture) =>
        TextureRules.Plan(game, name, picture.Width, picture.Height, PictureTraitsReader.Measure(picture.Rgba, picture.Width, picture.Height), state.TextureQualitySteps);
}
