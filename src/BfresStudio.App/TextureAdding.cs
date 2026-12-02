using BfresStudio.Import;
using NativeFileDialogSharp;

namespace BfresStudio;

/// <summary>Asks for picture files or the game's own texture files, and adds their textures to the open file or puts one in the place of another.</summary>
/// <remarks>
/// One pick is one undoable edit. Pictures are stored as the game stores that name, with duplicates numbered. Game BNTXs, loose or in a BFRES, are copied as is, TXTGs re-encoded, and existing names skipped with a message.
/// Replacements keep the format where possible.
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
            if (state.Message is null) state.Message = $"Added {Words.Count(edits.Count, "texture")}. Assign them on the Materials tab.";
        }
        catch (Exception e) when (e is InvalidDataException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            state.Failed(e);
        }
    }

    public void AddGameFiles()
    {
        if (state.Document is not { Editor: not null } document) return;
        DialogResult result = Dialog.FileOpenMultiple("bntx,txtg,zs,sbfres,bfres", Path.GetDirectoryName(document.Path));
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
            state.Failed(e);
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
            if (texture.Layered)
            {
                state.Edit(new ReplaceTextureLayer(name, state.SelectedLayer, picture.Width, picture.Height, picture.Rgba));
                if (state.Message is null) state.Message = $"Replaced layer {state.SelectedLayer} of {name}. Save to write it.";
                return;
            }

            TexturePlan plan = FormatChoices.Keep(PlanFor(game, name, picture), texture.Layout, game, name, traits);
            state.Edit(new ReplaceTexture(name, picture.Width, picture.Height, picture.Rgba, plan));
            if (state.Message is null) state.Message = $"Replaced {name}: {plan.Width} x {plan.Height} {plan.Target.Family}, {plan.Mips} mip level{(plan.Mips == 1 ? "" : "s")}. Save to write it.";
        }
        catch (Exception e) when (e is InvalidDataException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            state.Failed(e);
        }
    }

    private static Notice AlreadyThere(IReadOnlyList<string> names)
    {
        bool one = names.Count == 1;
        string listed = string.Join(", ", names.Take(3)) + (names.Count > 3 ? $" and {names.Count - 3} more" : "");
        return new Notice(one ? "That already exists!" : "Those already exist!",
            $"{listed} {(one ? "is already a texture" : "are already textures")} of this file, so {(one ? "it was" : "they were")} not added. To change {(one ? "it" : "one")}, pick it in the Textures tab and press Replace Selected.");
    }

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

    private TexturePlan PlanFor(TextureGame game, string name, LoadedPicture picture) =>
        TextureRules.Plan(game, name, picture.Width, picture.Height, PictureTraitsReader.Measure(picture.Rgba, picture.Width, picture.Height), state.TextureQualitySteps);
}
