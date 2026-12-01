namespace BfresStudio.Import;

/// <summary>When a glTF animation holds keys, set against the frames of the game that plays it.</summary>
/// <remarks>
/// Tools re-saving at their own rate key between game frames and skip many. A frame counts as the game's when the file matches the clip at the keyed moments around it; gaps over a tenth of a second
/// are checked every frame. Such tools may also end up to a frame short.
/// </remarks>
internal sealed class GltfTimeline
{
    // Instant: keys closer than this are one moment.
    private const float Instant = 1e-4f, Widest = 0.1f;
    // How close an end must be to a whole frame to count as on it.
    private const float OnFrame = 0.01f;
    private static readonly float[] Usual = [24000f / 1001f, 24f, 25f, 30000f / 1001f, 30f, 48f, 50f, 60000f / 1001f, 60f];

    private readonly float _rate;
    // Candidate save rates; the keys decide where they can.
    private readonly float[] _saved;
    private readonly bool _told;

    // keys are in seconds from the start, in any order.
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
        // Most of more than two keys sit one file frame apart.
        _told = steps.Count > 1;
        _saved = _told ? [1f / steps.Order().ElementAt(steps.Count / 2)] : Usual;
    }

    public float[] Moments { get; }

    public static float[] Seconds(int count, float rate) => [.. Enumerable.Range(0, count).Select(f => f / rate)];

    // An end one file frame from the game clip's counts as the same length.
    public int Count(int? game)
    {
        float end = Moments[^1];
        // A guessed rate must land the end on a frame; a keyed rate is too rough for that over long clips.
        bool Beside(float saved, float wanted) => MathF.Abs(end - wanted) * saved < 1f - OnFrame && (_told || MathF.Abs(end * saved - MathF.Round(end * saved)) < OnFrame);
        return game is { } frames && _saved.Any(s => Beside(s, (frames - 1) / _rate)) ? frames : Math.Max(0, (int)MathF.Round(end * _rate)) + 1;
    }

    // Which frames keep the game's values, given where the file matches.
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
