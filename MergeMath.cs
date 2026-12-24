using Keen.VRage.Library.Mathematics;

namespace SE2MergeBlock;

/// <summary>A connection face in its own grid's space: its middle and the way it looks.</summary>
public readonly record struct Face(Vector3 Middle, Vector3 Normal);

/// <summary>How grid A has to sit in grid B's space so that the two faces meet. Always whole cells and quarter turns.</summary>
public readonly record struct Fit(Quaternion Turn, Vector3 Offset);

/// <summary>One grid as a moving body. Centre: centre of mass, in the grid's own space. InvMass 0: can't move.</summary>
public struct Body
{
    public Vector3D Position;
    public Quaternion Orientation;
    public Vector3 Centre, Velocity, Spin;
    public double InvMass;

    public readonly Vector3D ToWorld(Vector3 local) => Position + (Vector3D)(Orientation * local);
    public readonly Vector3 VelocityAt(Vector3D point) => Velocity + Vector3.Cross(Spin, (Vector3)(point - ToWorld(Centre)));
}

/// <summary>The geometry of two merge blocks: which way they fit together, and the pull that gets them there.</summary>
public static class MergeMath
{
    public const float Cell = 0.25f;

    /// <summary>The 24 ways to turn a grid by quarter turns.</summary>
    public static readonly Quaternion[] QuarterTurns = MakeQuarterTurns();

    private static Quaternion[] MakeQuarterTurns()
    {
        var found = new List<Quaternion> { Quaternion.Identity };
        Quaternion[] steps = [Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2)];
        for (int i = 0; i < found.Count; i++)
            foreach (var s in steps)
            {
                var q = Quaternion.Normalize(s * found[i]);
                if (!found.Any(f => MathF.Abs(Quaternion.Dot(f, q)) > 0.99f))
                    found.Add(q);
            }
        return found.ToArray();
    }

    /// <summary>The fit that turns A the least from where it is now, or null if the faces don't look at each other.</summary>
    /// <param name="now">A's present orientation in B's space.</param>
    public static Fit? FindFit(Face a, Face b, Quaternion now, float maxAngle)
    {
        if (Vector3.Dot(Vector3.Normalize(now * a.Normal), b.Normal) > -MathF.Cos(maxAngle))
            return null;
        Quaternion best = default;
        float bestDot = -1;
        foreach (var q in QuarterTurns)
        {
            if (Vector3.Dot(q * a.Normal, b.Normal) > -0.9f)
                continue;
            float dot = MathF.Abs(Quaternion.Dot(q, Quaternion.Normalize(now)));
            if (dot > bestDot)
                (best, bestDot) = (q, dot);
        }
        var exact = b.Middle - best * a.Middle;
        var snapped = new Vector3(MathF.Round(exact.X / Cell), MathF.Round(exact.Y / Cell), MathF.Round(exact.Z / Cell)) * Cell;
        return bestDot < 0 || (exact - snapped).Length() > 0.02f ? null : new Fit(best, snapped);
    }

    /// <summary>How far A's face is from where it belongs (world, metres) and how far A still has to turn (world, axis times radians).</summary>
    public static (Vector3 Move, Vector3 Turn) Error(in Body a, in Body b, Face faceA, Face faceB, Fit fit)
    {
        var move = (Vector3)(b.ToWorld(faceB.Middle) - a.ToWorld(faceA.Middle));
        var d = Quaternion.Normalize(b.Orientation * fit.Turn * Quaternion.Conjugate(a.Orientation));
        if (d.W < 0)
            d = new Quaternion(-d.X, -d.Y, -d.Z, -d.W);
        var v = new Vector3(d.X, d.Y, d.Z);
        float s = v.Length();
        return (move, s < 1e-6f ? Vector3.Zero : v * (2 * MathF.Atan2(s, d.W) / s));
    }

    /// <summary>
    /// One tick of the magnets: changes both bodies' speeds so that A's face closes in on B's. What the pair does together
    /// (flying along, falling) is left alone, and the lighter body does most of the moving.
    /// </summary>
    public static void Pull(ref Body a, ref Body b, Vector3 point, Vector3 move, Vector3 turn, Tuning t)
    {
        double both = a.InvMass + b.InvMass;
        if (both <= 0)
            return;
        float shareA = (float)(a.InvMass / both), shareB = 1 - shareA;
        var spin = Limit(Limit(turn * t.Stiffness, t.MaxTurnSpeed) - (a.Spin - b.Spin), t.MaxTurnChange);
        a.Spin += spin * shareA;
        b.Spin -= spin * shareB;
        var at = a.ToWorld(point);
        var push = Limit(Limit(move * t.Stiffness, t.MaxPullSpeed) - (a.VelocityAt(at) - b.VelocityAt(at)), t.MaxPullChange);
        a.Velocity += push * shareA;
        b.Velocity -= push * shareB;
    }

    public static Vector3 Limit(Vector3 v, float most) => v.Length() is var l && l > most ? v * (most / l) : v;
}
