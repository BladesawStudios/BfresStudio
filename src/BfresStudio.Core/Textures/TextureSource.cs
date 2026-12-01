namespace BfresStudio;

/// <summary>The picture a texture of the open file is made from and how it is stored, kept so that its format can be chosen again without losing more each time.</summary>
/// <remarks>
/// <see cref="Base"/> is the plan a picked format is laid out from: the rules' own choice for a picture that was added (<see cref="HasAutomatic"/>), or the way the file stored a texture that was already in it, whose picture is then
/// its decoded channels put back where they came from. A texture with <see cref="WriteGameFile"/> set is also written as a game texture file when the model is saved.
/// </remarks>
public sealed record TextureSource(int Width, int Height, byte[] Rgba, TexturePlan Base, TexturePlan Plan, bool HasAutomatic, bool WriteGameFile)
{
    public static TextureSource FromStored(string name, StoredFormat stored, string swizzle, int width, int height, int mips, byte[] channels)
    {
        TexturePacking packing = TextureRules.PackingOf(stored.Family, swizzle);
        byte[] picture = ChannelMapping.Unpack(channels, packing, stored.Family, swizzle);
        (bool linear, bool normal) = TextureRules.Averaging(packing, stored, TextureName.Role(name), PictureTraitsReader.Measure(picture, width, height));
        TexturePlan plan = new(stored, swizzle, width, height, mips, packing, "as the file stored it", linear, normal);
        return new TextureSource(width, height, picture, plan, plan, false, true);
    }
}
