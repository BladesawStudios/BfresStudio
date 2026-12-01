using ImGuiNET;
using Silk.NET.Input;

namespace BfresStudio;

/// <summary>Tells ImGui when Ctrl, Shift, Alt and Super are held, which its Silk backend does not.</summary>
/// <remarks>The backend sends the modifier keys as keys, but this ImGui reads its modifiers from their own events, so without these every Ctrl shortcut and Shift or Alt drag is dead.</remarks>
internal static class ModifierKeys
{
    public static void Follow(IKeyboard keyboard)
    {
        keyboard.KeyDown += (k, _, _) => Apply(key => k.IsKeyPressed(key));
        keyboard.KeyUp += (k, _, _) => Apply(key => k.IsKeyPressed(key));
    }

    internal static void Apply(Func<Key, bool> held)
    {
        ImGuiIOPtr io = ImGui.GetIO();
        io.AddKeyEvent(ImGuiKey.ModCtrl, held(Key.ControlLeft) || held(Key.ControlRight));
        io.AddKeyEvent(ImGuiKey.ModShift, held(Key.ShiftLeft) || held(Key.ShiftRight));
        io.AddKeyEvent(ImGuiKey.ModAlt, held(Key.AltLeft) || held(Key.AltRight));
        io.AddKeyEvent(ImGuiKey.ModSuper, held(Key.SuperLeft) || held(Key.SuperRight));
    }
}
