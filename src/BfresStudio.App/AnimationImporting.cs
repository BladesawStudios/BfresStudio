using BfresStudio.Import;
using NativeFileDialogSharp;

namespace BfresStudio;

/// <summary>Reads the animations of a glTF file for a model of the open file, offers them to the user, and writes those taken into the files picked for them.</summary>
/// <remarks>
/// A clip is read against the game's clip of its name where the model has one listed. Clips for the open file are an edit of it, which saving writes. Clips for another file are written at once, into the
/// mod folder the user picks where the file is a game's, over what an earlier import left there; that file is then listed and the first of its new clips played.
/// </remarks>
internal sealed class AnimationImporting(StudioState state, BackgroundJob job, AnimationLoader loader, ModFolder mods)
{
    // The model is the one the file's names tell, and the selected one where they do not, unless one is given.
    public void Read(string? path, int? model)
    {
        if (state.Document is not { Models.Count: > 0 } document)
        {
            state.Message = "Open the model the animations are for first.";
            return;
        }

        if (path is null)
        {
            DialogResult result = Dialog.FileOpen("glb,gltf", GameFolders.IsVanilla(document.Path) ? null : Path.GetDirectoryName(document.Path));
            if (!result.IsOk) return;
            path = result.Path;
        }

        GameAnimations game = GameAnimations.For(state.Animations.Actors, document);
        IReadOnlyList<FoundAnimations> used = AnimationSearch.Find(state.Animations.Listed(document), document, "", ClipScope.Used, game, state.Animations.Opened);
        string[] romfs = [.. state.Settings.RomfsPaths];
        string file = path;
        int selected = state.Selection.Model;
        job.Start($"Reading {Path.GetFileName(file)}...", () =>
        {
            PendingImport pending = Offer(file, document, model, selected, used, romfs);
            return () =>
            {
                // A file of several models shows the window even with nothing in it, since another model may take something.
                bool shown = pending.Offers.Count > 0 || document.Models.Count > 1;
                state.Message = shown ? null : string.Join(' ', pending.Notes);
                if (shown) state.Animations.Exchange.Pending = pending;
            };
        });
    }

    private static PendingImport Offer(string path, ModelDocument document, int? picked, int selected, IReadOnlyList<FoundAnimations> used, string[] romfs)
    {
        Dictionary<string, IReadOnlyList<AnimationClip>> read = new(StringComparer.OrdinalIgnoreCase);
        if (document.Animations is { } own) read[document.Path] = own;
        string[] Holding(string name, ClipKind family) => [.. used.Where(f => f.Entry.Clips.Any(c => c.Name == name && c.Kind.Family() == family)).Select(f => f.Entry.Path)];
        AnimationClip? Like(string name, ClipKind family)
        {
            if (Holding(name, family).FirstOrDefault() is not { } file) return null;
            if (!read.TryGetValue(file, out var clips)) read[file] = clips = AnimationReader.Read(file, romfs, document).Clips;
            return clips.FirstOrDefault(c => c.Name == name && c.Kind.Family() == family);
        }

        byte[] bytes = File.ReadAllBytes(path);
        int model = picked ?? GltfImporter.ModelOf(bytes, path, document, selected);
        AnimationImport import = GltfImporter.Read(bytes, path, document, model, Like);
        IEnumerable<string> listed = used.Select(f => f.Entry.Path);
        // The open file can take clips even where it has none yet.
        string[] targets = [.. (document.Editor is null ? listed : listed.Append(document.Path)).Distinct(StringComparer.OrdinalIgnoreCase)];
        ImportOffer[] offers = [.. import.Clips.Select(c =>
        {
            ClipKind family = c.Clip.Kind.Family();
            string[] held = Holding(c.Clip.Name, family);
            string? target = held.FirstOrDefault() ?? used.FirstOrDefault(f => f.Entry.Clips.Any(e => e.Kind.Family() == family))?.Entry.Path;
            return new ImportOffer(c, target ?? targets.FirstOrDefault() ?? "", held);
        })];
        IEnumerable<string> notes = targets.Length > 0 ? import.Notes : import.Notes.Append("There is no animation file to put them in: open the one they are for.");
        return new PendingImport(path, model, offers, targets, [.. notes]);
    }

    public void Place(int model, IReadOnlyList<ClipPlacement> placements)
    {
        if (state.Document is not { } document || (uint)model >= (uint)document.Models.Count) return;
        bool Own(ClipPlacement p) => document.Editor is not null && p.Target.Equals(document.Path, StringComparison.OrdinalIgnoreCase);
        ClipPlacement[] own = [.. placements.Where(Own)], others = [.. placements.Where(p => !Own(p))];
        if (others.Length > 0 && Destinations(others) is { } files) Write(document, model, files);
        if (own.Length == 0) return;
        state.Edit(new ImportAnimations(model, [.. own.Select(p => p.Clip)]));
        if (ReferenceEquals(state.Document, document)) return;
        Play(document.Path, own[0].Clip);
        if (others.Length == 0) state.Message = $"Imported {own.Length} animation{(own.Length == 1 ? "" : "s")} into {document.Name}. Save to write the file.";
    }

    // Where each file is read from and written to, or null when the user would not say where a game file goes.
    private List<(string Source, string Target, AnimationClip[] Clips)>? Destinations(ClipPlacement[] placements)
    {
        Dictionary<string, string> folders = new(StringComparer.OrdinalIgnoreCase);
        List<(string, string, AnimationClip[])> files = [];
        foreach (IGrouping<string, ClipPlacement> group in placements.GroupBy(p => p.Target, StringComparer.OrdinalIgnoreCase))
        {
            string target = group.Key;
            if (GameFolders.Find(group.Key) is { } romfs)
            {
                if (!folders.TryGetValue(romfs, out string? folder))
                {
                    if (mods.Pick(romfs) is not { } picked) return null;
                    folders[romfs] = folder = picked;
                }

                target = Path.Combine(folder, Path.GetRelativePath(romfs, group.Key));
            }

            files.Add((File.Exists(target) ? target : group.Key, target, [.. group.Select(p => p.Clip)]));
        }

        return files;
    }

    private void Write(ModelDocument document, int model, List<(string Source, string Target, AnimationClip[] Clips)> files)
    {
        string[] romfs = [.. state.Settings.RomfsPaths, .. (GameFolders.Find(document.Path) is { } own ? new[] { own } : [])];
        job.Start("Writing animations...", () =>
        {
            foreach (var (source, target, clips) in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target))!);
                AnimationSaver.Save(source, target, document, model, clips, romfs);
            }

            return () =>
            {
                int count = files.Sum(f => f.Clips.Length);
                string said = $"Saved {count} animation{(count == 1 ? "" : "s")} into {string.Join(", ", files.Select(f => f.Target))}.";
                foreach (var (_, target, clips) in files)
                    loader.Add(target, () =>
                    {
                        if (target == files[0].Target) Play(target, clips[0]);
                        state.Message = said;
                    });
            };
        });
    }

    private void Play(string file, AnimationClip clip) => state.Animations.RequestClip(new ClipReference(file, clip.Name, clip.Kind));
}
