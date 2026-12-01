using BfresStudio.Import;

namespace BfresStudio;

/// <summary>What a save adds to its message about a file the game reads from a pack.</summary>
/// <remarks>Empty for a file the game reads loose.</remarks>
internal static class SaveNotes
{
    public static string Of(PackedSave? save) => save switch
    {
        null => "",
        { Written: true } => $" Also written into {save.Pack}.",
        _ => $" The game reads this file from {save.Pack}: save into a mod's Model folder to change it there.",
    };
}
