namespace PhantomMotion;

public readonly record struct Bounds(int Width, int Height)
{
    public int Left { get; } = (int)(Width * 0.05);
    public int Top { get; } = (int)(Height * 0.05);
    public int Right { get; } = Width - (int)(Width * 0.05);
    public int Bottom { get; } = Height - (int)(Height * 0.05);
    public int TargetLeft { get; } = (int)(Width * 0.05) + 30;
    public int TargetTop { get; } = (int)(Height * 0.05) + 30;
    public int TargetRight { get; } = Width - (int)(Width * 0.05) - 30;
    public int TargetBottom { get; } = Height - (int)(Height * 0.05) - 30;
}

public sealed class SessionState(Bounds bounds, double diagonal)
{
    private const int MaxRecentTargets = 8;
    private readonly List<NativeMethods.Point> recent = [];

    public int ClampScreenX(double value) => (int)Math.Clamp(value, 0, bounds.Width - 1);
    public int ClampScreenY(double value) => (int)Math.Clamp(value, 0, bounds.Height - 1);
    public int ClampX(double value) => (int)Math.Clamp(value, bounds.Left, bounds.Right);
    public int ClampY(double value) => (int)Math.Clamp(value, bounds.Top, bounds.Bottom);

    public double Distance(NativeMethods.Point a, NativeMethods.Point b) =>
        Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2));

    public bool IsNearEdge(NativeMethods.Point point) =>
        point.X <= bounds.Left + 10 || point.X >= bounds.Right - 10 ||
        point.Y <= bounds.Top + 10 || point.Y >= bounds.Bottom - 10;

    public NativeMethods.Point RandomInterior(Random random) => new()
    {
        X = random.Next((int)(bounds.Width * 0.20), (int)(bounds.Width * 0.80)),
        Y = random.Next((int)(bounds.Height * 0.20), (int)(bounds.Height * 0.80))
    };

    public NativeMethods.Point RandomTarget(NativeMethods.Point current, Random random)
    {
        double minimumTravel = Math.Max(180, diagonal * 0.22);
        double minimumSeparation = Math.Max(120, diagonal * 0.10);
        NativeMethods.Point best = default;
        double bestScore = -1;

        for (int attempt = 0; attempt < 150; attempt++)
        {
            var candidate = new NativeMethods.Point
            {
                X = random.Next(bounds.TargetLeft, Math.Max(bounds.TargetLeft + 1, bounds.TargetRight)),
                Y = random.Next(bounds.TargetTop, Math.Max(bounds.TargetTop + 1, bounds.TargetBottom))
            };
            double distanceFromCursor = Distance(current, candidate);
            if (distanceFromCursor < minimumTravel)
                continue;

            double score = distanceFromCursor;
            bool valid = true;
            foreach (var previous in recent)
            {
                double separation = Distance(previous, candidate);
                if (separation < minimumSeparation)
                {
                    valid = false;
                    break;
                }
                score = Math.Min(score, separation);
            }

            if (valid)
                return candidate;
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        if (bestScore >= 0)
            return best;
        return new NativeMethods.Point
        {
            X = random.Next(bounds.TargetLeft, Math.Max(bounds.TargetLeft + 1, bounds.TargetRight)),
            Y = random.Next(bounds.TargetTop, Math.Max(bounds.TargetTop + 1, bounds.TargetBottom))
        };
    }

    public NativeMethods.Point ControlPoint(NativeMethods.Point start, NativeMethods.Point end, double distance, Random random)
    {
        double curve = Math.Min(distance * 0.35, 220) * (0.3 + random.Next(70) / 100.0);
        double angle = random.Next(360) * Math.PI / 180.0;
        return new NativeMethods.Point
        {
            X = ClampX(((start.X + end.X) / 2.0) + (Math.Cos(angle) * curve)),
            Y = ClampY(((start.Y + end.Y) / 2.0) + (Math.Sin(angle) * curve))
        };
    }

    public void Remember(NativeMethods.Point target)
    {
        recent.Add(target);
        if (recent.Count > MaxRecentTargets)
            recent.RemoveAt(0);
    }
}
