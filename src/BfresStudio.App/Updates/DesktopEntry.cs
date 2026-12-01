using System.Runtime.Versioning;

namespace BfresStudio;

/// <summary>Writes the studio's entry for a Linux desktop's menu of programs, as the Desktop Entry Specification has it.</summary>
/// <remarks>The entry is in the user's data folder (XDG_DATA_HOME, or ~/.local/share) and its picture beside the installed program, so no system folder is touched.</remarks>
[SupportedOSPlatform("linux")]
internal static class DesktopEntry
{
    public static void Write(string install)
    {
        string icon = Path.Combine(install, "BfresStudio.png");
        using (Stream? picture = typeof(DesktopEntry).Assembly.GetManifestResourceStream("icon256.png"))
        {
            if (picture is not null)
            {
                using FileStream file = File.Create(icon);
                picture.CopyTo(file);
            }
        }

        string applications = Path.Combine(UserFolders.Local, "applications");
        Directory.CreateDirectory(applications);
        File.WriteAllText(Path.Combine(applications, "BfresStudio.desktop"), Text(StudioProcess.Executable(install), icon));
    }

    private static string Text(string executable, string icon) => string.Join('\n',
        "[Desktop Entry]",
        "Type=Application",
        "Name=BfresStudio",
        "Comment=A viewer and editor for Nintendo BFRES model files",
        $"Exec={Argument(executable)} %f",
        $"Icon={Value(icon)}",
        "Terminal=false",
        "Categories=Graphics;3DGraphics;",
        "StartupWMClass=BfresStudio",
        "");

    // A quoted argument of an Exec line: its own reserved characters first, then the escaping every value gets.
    private static string Argument(string text)
    {
        string quoted = text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("`", "\\`").Replace("$", "\\$").Replace("%", "%%");
        return Value($"\"{quoted}\"");
    }

    private static string Value(string text) => text.Replace("\\", "\\\\");
}
