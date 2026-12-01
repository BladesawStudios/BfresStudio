namespace BfresStudio.Core.Tests;

public sealed class ShadedFailureReportTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bfs-shaded-").FullName;
    private readonly StudioState _state = new();
    private readonly Notices _notices = new();
    private readonly Failing _shaded = new();

    private string Log => Path.Combine(_folder, "logs", "shaded.log");

    public ShadedFailureReportTests()
    {
        _state.Shaded = _shaded;
        _state.Viewport.Mode = RenderMode.Shaded;
    }

    public void Dispose() => Directory.Delete(_folder, true);

    private ShadedFailureReport Report(string? log = null) => new(_state, _notices, "Some Graphics", log ?? Log);

    private static ShadedFailure Failure(string reason, bool nothingToShow) => ShadedFailure.Of(new InvalidOperationException(reason), nothingToShow);

    private static ModelDocument Document() => new("m.bfres", "Switch", "10", [new ModelData("m", [], [])], [], [], null, []);

    [Fact]
    public void AViewWithNothingToShowIsTurnedOffAndTheUserTold()
    {
        _shaded.Next = Failure("The shaders did not compile.", true);
        Report().Follow();
        Assert.Equal(RenderMode.Textured, _state.Viewport.Mode);
        string body = _notices.Current!.Body;
        Assert.StartsWith("The shaders did not compile.", body);
        Assert.Contains("Some Graphics", body);
        Assert.Contains("requires OpenGL 4.5", body);
        Assert.Contains("textured view", body);
        Assert.Contains(Log, body);
        Assert.Contains("The shaders did not compile.", File.ReadAllText(Log));
    }

    [Fact]
    public void AViewThatStillHasAPictureStaysOn()
    {
        _shaded.Next = Failure("A thumbnail failed.", false);
        Report().Follow();
        Assert.Equal(RenderMode.Shaded, _state.Viewport.Mode);
        Assert.DoesNotContain("textured view", _notices.Current!.Body);
    }

    [Fact]
    public void AReasonIsGivenOnceForAFile()
    {
        ShadedFailureReport report = Report();
        _shaded.Next = Failure("A thumbnail failed.", false);
        report.Follow();
        _notices.Dismiss();
        _shaded.Next = Failure("A thumbnail failed.", false);
        report.Follow();
        Assert.Null(_notices.Current);
        _state.Open(Document());
        _shaded.Next = Failure("A thumbnail failed.", false);
        report.Follow();
        Assert.NotNull(_notices.Current);
    }

    [Fact]
    public void TurningTheViewOffIsSaidEvenForAReasonAlreadyGiven()
    {
        ShadedFailureReport report = Report();
        _shaded.Next = Failure("The shaders did not compile.", true);
        report.Follow();
        _notices.Dismiss();
        _state.Viewport.Mode = RenderMode.Shaded;
        _shaded.Next = Failure("The shaders did not compile.", true);
        report.Follow();
        Assert.Equal(RenderMode.Textured, _state.Viewport.Mode);
        Assert.NotNull(_notices.Current);
    }

    [Fact]
    public void ALogThatCannotBeWrittenIsNotPointedTo()
    {
        _shaded.Next = Failure("The shaders did not compile.", true);
        Report(_folder).Follow();
        Assert.DoesNotContain("Details are in", _notices.Current!.Body);
    }

    private sealed class Failing : IShadedProvider
    {
        public ShadedFailure? Next { get; set; }

        public ShadedFailure? TakeFailure()
        {
            ShadedFailure? taken = Next;
            Next = null;
            return taken;
        }

        public string Status => "";

        public ShadedOptions Options => ShadedOptions.None;

        public bool Busy => false;

        public string Activity => "";

        public float Progress => -1f;

        public void ReleaseCache() { }

        public void DocumentChanged(ModelDocument? document) { }

        public ShadedFrame? Render(OrbitCamera camera, int width, int height) => null;

        public void DocumentEdited(ModelDocument document) { }

        public void Preview(ModelDocument? shown) { }

        public void SetHiddenMaterials(IReadOnlyCollection<MaterialSelection> materials) { }

        public void Pose(PosedFrame? frame) { }

        public ShadedFrame? MaterialPreview(int model, int material, PreviewShape shape) => null;

        public ShadedFrame? CataloguePreview(CataloguePreviewRequest request) => null;

        public string CatalogueNote => "";
    }
}
