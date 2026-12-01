using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;

namespace BfresStudio;

/// <summary>Writes a Windows shortcut that carries the program's AppUserModelID.</summary>
/// <remarks>With the ID the running window and a pinned shortcut share one taskbar button. The shell offers no other way than its COM objects, whose unused methods are declared only to keep their places.</remarks>
[SupportedOSPlatform("windows")]
internal static class WindowsShortcut
{
    private const ushort Text = 31; // VT_LPWSTR

    public static void Write(string path, string target, string appId)
    {
        IShellLink link = (IShellLink)new ShellLink();
        Value id = new() { Type = Text, Pointer = Marshal.StringToCoTaskMemUni(appId) };
        try
        {
            link.SetPath(target);
            link.SetWorkingDirectory(Path.GetDirectoryName(target)!);
            link.SetDescription("A viewer and editor for Nintendo BFRES model files");
            IPropertyStore properties = (IPropertyStore)link;
            Key appUserModelId = new() { Set = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 };
            properties.SetValue(ref appUserModelId, ref id);
            properties.Commit();
            ((IPersistFile)link).Save(path, true);
        }
        finally
        {
            Marshal.FreeCoTaskMem(id.Pointer);
            Marshal.FinalReleaseComObject(link);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Key
    {
        public Guid Set;
        public uint Id;
    }

    // A PROPVARIANT holding a string.
    [StructLayout(LayoutKind.Sequential)]
    private struct Value
    {
        public ushort Type, Reserved1, Reserved2, Reserved3;
        public nint Pointer, Rest;
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLink
    {
        void GetPath();
        void GetIDList();
        void SetIDList();
        void GetDescription();
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string description);
        void GetWorkingDirectory();
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
        void GetArguments();
        void SetArguments();
        void GetHotkey();
        void SetHotkey();
        void GetShowCmd();
        void SetShowCmd();
        void GetIconLocation();
        void SetIconLocation();
        void SetRelativePath();
        void Resolve();
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount();
        void GetAt();
        void GetValue();
        void SetValue(ref Key key, ref Value value);
        void Commit();
    }
}
