namespace BfresStudio;

/// <summary>An FBX file that was picked for import: where it came from and what it holds.</summary>
public sealed record FbxSource(string Path, byte[] Bytes)
{
    public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);
}
