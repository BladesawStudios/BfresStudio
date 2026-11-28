using BfresStudio.Import;

namespace BfresStudio;

/// <summary>Keeps the state's material catalogue that of the open file's game: read from where it was saved, or else from the game's models and then saved.</summary>
/// <remarks>
/// <see cref="Follow"/> is called when another file is open and starts a read only when its romfs differs from the last one. The read runs on a worker thread; until it ends there is no catalogue and
/// <see cref="StudioState.CatalogueStatus"/> says what is being done. One that another game's has overtaken is dropped.
/// </remarks>
internal sealed class CatalogueReader(StudioState state)
{
    private volatile string? _romfs;

    public void Follow()
    {
        if (state.Document is not { } document) return;
        string? romfs = GameFolders.Find(document.Path) ?? state.Settings.RomfsPaths.FirstOrDefault(GameFolders.Is);
        if (romfs == _romfs) return;
        _romfs = romfs;
        state.Catalogue = null;
        state.CatalogueGame = romfs is null ? ShadedGame.Unknown : GameFolders.Of(romfs);
        state.CatalogueRomfs = romfs;
        state.CatalogueStatus = romfs is null ? null : "Reading the game's materials...";
        if (romfs is not null) Task.Run(() => Read(romfs));
    }

    private void Read(string romfs)
    {
        try
        {
            MaterialCatalogue catalogue = MaterialCatalogueBuilder.LoadSaved(romfs) ?? Build(romfs);
            if (_romfs != romfs) return;
            state.Catalogue = catalogue;
            state.CatalogueStatus = catalogue.Kinds.Count == 0 ? "No model files were found in this romfs." : null;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            if (_romfs == romfs) state.CatalogueStatus = $"The game's materials could not be read: {e.Message}";
        }
    }

    private MaterialCatalogue Build(string romfs)
    {
        using BfShaderSharp.Assets.RomfsFiles files = new(romfs);
        MaterialCatalogue built = MaterialCatalogueBuilder.Build(romfs, files.ExternalNames(), new Progress<string>(text => state.CatalogueStatus = text));
        if (built.Kinds.Count > 0) MaterialCatalogueBuilder.Save(romfs, built);
        return built;
    }
}
