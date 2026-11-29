using BfresSharp.Model;
using BfresSharp.Model.Animation;

namespace BfresStudio.Import.Tests;

public sealed class ClipListingTests
{
    [Fact]
    public void AListingSaysWhatTheReadClipsSay()
    {
        MaterialAnimItem item = new() { Name = "Mt", Constants = [new AnimConstant(0, 1), new AnimConstant(4, 0)] };
        item.ParamAnimInfos.Add(new ParamAnimInfo { Name = "tex_srt0", ConstantCount = 2 });
        item.PatternAnimInfos.Add(new PatternAnimInfo { Name = "_a0", CurveIndex = -1, BeginConstant = 0 });
        ResFile file = new();
        file.MaterialAnims.Add("a", new MaterialAnim { Name = "a", FrameCount = 4, Items = [item], TextureNames = ["x", "y"] });

        (string Name, int Frames, bool Loop, ClipKind Kind, IEnumerable<string> Targets) listed = Assert.Single(ClipListing.Of(file, null));
        AnimationClip read = Assert.Single(AnimationReader.Clips(file, null));
        Assert.Equal((read.Name, read.FrameCount, read.Loop, read.Kind), (listed.Name, listed.Frames, listed.Loop, listed.Kind));
        Assert.Equal(read.Targets, listed.Targets);
    }
}
