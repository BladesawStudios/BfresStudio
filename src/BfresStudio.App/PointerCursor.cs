using Silk.NET.Input;

namespace BfresStudio;

/// <summary>Gives the pointer the shape the interface asks for.</summary>
/// <remarks>A shape the system does not have shows as its ordinary pointer. The cursor is only touched when the shape changes.</remarks>
internal static class PointerCursor
{
    public static void Show(ICursor cursor, PointerShape shape)
    {
        StandardCursor wanted = shape switch
        {
            PointerShape.Text => StandardCursor.IBeam,
            PointerShape.Hand => StandardCursor.Hand,
            PointerShape.Move => StandardCursor.ResizeAll,
            PointerShape.ResizeAcross => StandardCursor.HResize,
            PointerShape.ResizeUpDown => StandardCursor.VResize,
            PointerShape.ResizeRisingDiagonal => StandardCursor.NeswResize,
            PointerShape.ResizeFallingDiagonal => StandardCursor.NwseResize,
            PointerShape.NotAllowed => StandardCursor.NotAllowed,
            _ => StandardCursor.Default,
        };
        if (!cursor.IsSupported(wanted)) wanted = StandardCursor.Default;
        if (cursor.StandardCursor != wanted) cursor.StandardCursor = wanted;
    }
}
