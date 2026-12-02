using System.Text.RegularExpressions;
using BfresStudio.Import;
using NativeFileDialogSharp;

namespace BfresStudio;

/// <summary>Asks for the pictures of an array, cube map or volume, and adds the texture they make.</summary>
/// <remarks>The pictures go in the order of their file names. The texture is named from what the names share, and stored as the game's rules say for that name, after the first picture.</remarks>
internal sealed partial class LayeredAdding(StudioState state)
{
    public void Add(LayeredKind kind)
    {
        if (state.Document is not { Editor: not null } document) return;
        if (state.Game is not { } game)
        {
            state.Message = "The game of this file is not known; pick one under General > File > Game Profile.";
            return;
        }

        DialogResult result = Dialog.FileOpenMultiple("png,jpg,jpeg,tga,bmp", Path.GetDirectoryName(document.Path));
        if (!result.IsOk || result.Paths.Count == 0) return;
        try
        {
            string[] paths = [.. result.Paths.Order(StringComparer.OrdinalIgnoreCase)];
            if (kind == LayeredKind.Cube ? paths.Length != 6 : paths.Length < 2) throw new InvalidOperationException(kind == LayeredKind.Cube ? "A cube map needs six pictures." : "It needs at least two pictures.");
            LoadedPicture[] pictures = [.. paths.Select(TextureBaker.Read)];
            if (pictures.Any(p => p.Width != pictures[0].Width || p.Height != pictures[0].Height)) throw new InvalidOperationException("The pictures must all be the same size.");
            string stem = Trailing().Replace(Path.GetFileNameWithoutExtension(paths[0]), ""), name = stem;
            HashSet<string> taken = [.. document.Textures.Select(t => t.Name)];
            for (int n = 2; !taken.Add(name); n++) name = $"{stem}_{n}";
            LoadedPicture first = pictures[0];
            TexturePlan plan = TextureRules.Plan(game, name, first.Width, first.Height, PictureTraitsReader.Measure(first.Rgba, first.Width, first.Height), state.TextureQualitySteps);
            state.Edit(new AddLayeredTexture(name, game, kind, first.Width, first.Height, [.. pictures.Select(p => p.Rgba)], plan));
            if (state.Message is null) state.Message = $"Added {name} with {Words.Count(pictures.Length, "layer")}. Assign it on the Materials tab.";
        }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            state.Failed(e);
        }
    }

    // The numbers and dashes that tell one picture of a set from the next.
    [GeneratedRegex(@"[\s_\-.]*\d*$")]
    private static partial Regex Trailing();
}
