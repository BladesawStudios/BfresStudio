namespace BfresStudio.Import;

/// <summary>When a glTF animation holds keys, set against the frames of the game that plays it.</summary>
/// <remarks>
/// A tool that saves an animation at a rate of its own keys it between the game's frames and leaves many of those without a key. The moments it does key are where it can be held against the game's clip; a
/// frame is still the game's where the file does what the clip does at the moments on both sides of it. A stretch of more than a tenth of a second without a key is looked at in every frame of the game.
/// Such a tool also ends an animation on a frame of its own, up to one short of the game's end; its rate is told by its keys, and where all it holds stands still and has only two, any usual rate may have been it.
/// </remarks>
internal sealed class GltfTimeline
{
    // Keys closer than this are of one moment.
    private const float Instant = 1e-4f, Widest = 0.1f;
    // How near a whole frame of a rate an end is to count as on it.
    private const float OnFrame = 0.01f;
    private static readonly float[] Usual = [24000f / 1001f, 24f, 25f, 30000f / 1001f, 30f, 48f, 50f, 60000f / 1001f, 60f];

    private readonly float _rate;
    // The rates the file may have been saved at, which is the one its keys tell where they do.
    private readonly float[] _saved;
    private readonly bool _told;

    // keys are the times of the animation's keys, in seconds from its start and in any order.
    public GltfTimeline(IEnumerable<float> keys, float rate)
    {
        _rate = rate;
        List<float> moments = [0f], steps = [];
        foreach (float key in keys.Order())
        {
            float last = moments[^1];
            if (key - last <= Instant) continue;
            if (key - last > Widest)
                for (int f = (int)MathF.Floor((last + Instant) * rate) + 1; f / rate < key - Instant; f++) moments.Add(f / rate);
            steps.Add(key - last);
            moments.Add(key);
        }

        Moments = [.. moments];
        // Of more than two keys, most are a frame of the file's rate apart.
        _told = steps.Count > 1;
        _saved = _told ? [1f / steps.Order().ElementAt(steps.Count / 2)] : Usual;
    }

    public float[] Moments { get; }

    // The times of so many of the game's frames.
    public static float[] Seconds(int count, float rate) => [.. Enumerable.Range(0, count).Select(f => f / rate)];

    // How many of the game's frames the animation runs to. One that ends on the frame of its own rate next to where the game's clip of so many frames does is as long as that clip.
    public int Count(int? game)
    {
        float end = Moments[^1];
        // A rate that is only guessed at has to put the end on one of its frames; one told by the keys is too rough for that over a long animation.
        bool Beside(float saved, float wanted) => MathF.Abs(end - wanted) * saved < 1f - OnFrame && (_told || MathF.Abs(end * saved - MathF.Round(end * saved)) < OnFrame);
        return game is { } frames && _saved.Any(s => Beside(s, (frames - 1) / _rate)) ? frames : Math.Max(0, (int)MathF.Round(end * _rate)) + 1;
    }

    // Which of so many frames stay the game's, of which it has some number: alike says of each moment whether the file does there what the game's clip does.
    public bool[] Kept(IReadOnlyList<bool> alike, int count, int game)
    {
        bool[] kept = new bool[count];
        for (int f = 0, after = 0; f < Math.Min(count, game); f++)
        {
            float time = f / _rate;
            while (after < Moments.Length - 1 && Moments[after] < time - Instant) after++;
            int before = Moments[after] > time + Instant ? Math.Max(after - 1, 0) : after;
            kept[f] = alike[before] && alike[after];
        }

        return kept;
    }
}
