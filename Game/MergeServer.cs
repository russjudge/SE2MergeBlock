using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.Physicss;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Extensions;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using SE2Core;

namespace SE2MergeBlock.Game;

/// <summary>
/// Runs every merge block, on the server's tick (60 a second; none while the game is paused, so ticks are the clock here).
/// Finds pairs whose faces are close, pulls the two grids into line, joins them, and tells the game to look again at what
/// holds a grid together when a block is switched. Whether a block is on is the game's own setting, saved with the world.
/// </summary>
internal static class MergeServer
{
    private const int ScanEvery = 15, PairEvery = 5, Settling = 30, LookAgainAfter = 20, AfterMistake = 300, AfterFailedMerge = 3600;

    private sealed class Block
    {
        public required PowerableBlockComponent It;
        public required bool Large;
        public required long Since;
        public required int Id;
        public bool WasOn;
        /// <summary>How many more times the game is to work out this block's joint again, and the tick of the next time.</summary>
        public int Looks;
        public long LookAt;
        /// <summary>When to see whether switching it off parted the grid; 0 for not at all.</summary>
        public long PartedBy;
        public string Grid => It.Grid?.DisplayName.ToString() ?? "?";
    }

    private sealed class Hold
    {
        public required Block A, B;
        public required CubeGridComponent GridA, GridB;
        public required Fit Fit;
        public required long Since;
        public bool Joined;
    }

    private static readonly Dictionary<PowerableBlockComponent, Block> All = new();
    private static readonly List<Hold> Holds = new();
    /// <summary>Pairs that didn't work out, and when they may try again.</summary>
    private static readonly Dictionary<(Block, Block), (long Until, string Why)> Resting = new();
    private static Session? _session;
    private static long _tick, _retryAt;
    private static int _nextId, _pause = AfterMistake;
    private static bool _scanNow;

    private static bool Alive(Entity? e) => Parting.Alive(e);
    private static bool Ready(Block b) => Alive(b.It.Entity) && b.It.Enabled && b.It.Functional && b.It.Grid != null && Alive(b.It.Grid.Entity);

    public static void Leave()
    {
        if (_session == null)
            return;
        _session = null;
        All.Clear();
        Holds.Clear();
        Resting.Clear();
        _told.Clear();
        Parting.Leave();
        _scanNow = false;
        _tick = _retryAt = 0;
    }

    /// <summary>A mistake here must not switch the blocks off for good, so it is logged and tried again shortly.</summary>
    public static void Tick(Session server)
    {
        if (!ReferenceEquals(server, _session))
        {
            Leave();
            _session = server;
        }
        _tick++;
        if (_tick < _retryAt)
            return;
        try
        {
            if (_tick % ScanEvery == 1 || _scanNow)
            {
                _scanNow = false;
                Scan(server);
            }
            Parting.Tick(_tick);
            if (All.Count == 0)
                return;
            WatchSwitches();
            if (_tick % PairEvery == 0)
                FindPairs();
            foreach (var h in Holds.ToList())
                if (Work(server, h) is { } why)
                    Release(h, why);
        }
        catch (Exception e)
        {
            Log.Write($"Merge blocks stopped for {_pause / 60} s: {e}");
            _retryAt = _tick + _pause;
            _scanNow = true;   // whatever is gone must be off the list before the next try
            _pause = AfterMistake;
            foreach (var h in Holds.ToList())
                Release(h, "");
        }
    }

    private static void Scan(Session server)
    {
        var seen = new HashSet<PowerableBlockComponent>();
        foreach (var e in server.GetEntitiesOfType<PowerableBlockComponent>())
        {
            var it = e.TryGet<PowerableBlockComponent>();
            if (it?.Definition == null || !MergeBlocks.IsOurs(it.Definition.Guid) || it.Grid == null)
                continue;
            if (!Alive(it.Entity) || !Alive(it.Grid.Entity))
                continue;
            seen.Add(it);
            Parting.Watch(it.Grid);
            if (All.ContainsKey(it))
                continue;
            var b = All[it] = new Block { Id = _nextId++, It = it, Large = it.Definition.Guid == MergeBlocks.Large, Since = _tick, WasOn = it.Enabled };
            var partner = Joint.Partner(it);
            if (partner != null)
                (b.Looks, b.LookAt) = (1, _tick + Settling);   // face to face already: make sure the joint is up to date
            Log.Write($"Merge block ({(b.Large ? "large" : "small")}) on '{b.Grid}': {(b.WasOn ? "on" : "off")}{(partner != null ? ", face to face with another" : "")}{(Parting.TagsOf(it.Entity) is { Count: > 0 } was ? $", remembers {string.Join(", ", was.Select(t => $"'{t.Name}'"))}" : "")}.");
        }
        foreach (var gone in All.Keys.Where(k => !seen.Contains(k)).ToList())
            All.Remove(gone);
        foreach (var key in Resting.Where(r => r.Value.Until <= _tick || !All.ContainsKey(r.Key.Item1.It) || !All.ContainsKey(r.Key.Item2.It)).Select(r => r.Key).ToList())
            Resting.Remove(key);
    }

    /// <summary>When a block is switched, the game has to work out again what holds the grid together; it does any split itself.</summary>
    private static void WatchSwitches()
    {
        foreach (var b in All.Values)
        {
            if (!Alive(b.It.Entity) || b.It.Grid is not { } grid || !Alive(grid.Entity))
                continue;
            bool on = b.It.Enabled;
            if (on != b.WasOn)
            {
                b.WasOn = on;
                (b.Looks, b.LookAt) = (2, _tick);   // twice, in case blocks are being added or removed in this same tick
                bool facing = Joint.Partner(b.It) != null;
                b.PartedBy = facing && !on ? _tick + 3 * LookAgainAfter : 0;
                Log.Write($"Merge block on '{b.Grid}' switched {(on ? "on" : "off")}{(facing ? ", face to face with another" : "")}.");
            }
            if (b.PartedBy > 0 && _tick >= b.PartedBy)
            {
                b.PartedBy = 0;
                if (Joint.InGrid(b.It) && Joint.Partner(b.It) != null)
                    Log.Write($"'{b.Grid}' is still one grid: its halves are also joined somewhere else (or other blocks touch across the joint).");
            }
            // a block that only just appeared isn't in the grid's physics yet
            if (b.Looks == 0 || _tick < b.LookAt || _tick - b.Since < 5)
                continue;
            b.Looks--;
            b.LookAt = _tick + LookAgainAfter;
            // not for a block that was removed a moment ago
            if (Joint.InGrid(b.It) && Joint.Partner(b.It) != null)
                grid.BlockColliderChanged(b.It, CubeGridComponent.BlockColliderChangedSource.Door);
        }
    }

    private static void FindPairs()
    {
        var t = Tuning.Current;
        var busy = Holds.SelectMany(h => new[] { h.GridA, h.GridB }).ToHashSet();
        var open = All.Values.Where(b => _tick - b.Since > Settling && Ready(b) && !busy.Contains(b.It.Grid!))
            .Select(b => (Block: b, Face: Joint.FaceOf(b.It), At: BodyOf(b.It.Grid!))).ToList();
        var found = new List<(float Distance, Hold Hold)>();
        for (int i = 0; i < open.Count; i++)
            for (int j = i + 1; j < open.Count; j++)
            {
                var (a, b) = (open[i], open[j]);
                if (a.Block.Large != b.Block.Large || ReferenceEquals(a.Block.It.Grid, b.Block.It.Grid) || Resting.ContainsKey(Key(a.Block, b.Block)))
                    continue;
                float distance = (float)(a.At.ToWorld(a.Face.Middle) - b.At.ToWorld(b.Face.Middle)).Length();
                if (distance > (a.Block.Large ? t.LargeReach : t.SmallReach))
                    continue;
                var now = Quaternion.Conjugate(b.At.Orientation) * a.At.Orientation;
                if (MergeMath.FindFit(a.Face, b.Face, now, t.MaxAngle * MathF.PI / 180) is not { } fit)
                    continue;
                var point = a.At.ToWorld(a.Face.Middle);
                if ((a.At.VelocityAt(point) - b.At.VelocityAt(point)).Length() > t.MaxCatchSpeed)
                    continue;
                found.Add((distance, new Hold { A = a.Block, B = b.Block, GridA = a.Block.It.Grid!, GridB = b.Block.It.Grid!, Fit = fit, Since = _tick }));
            }
        foreach (var (distance, h) in found.OrderBy(f => f.Distance))
        {
            if (busy.Contains(h.GridA) || busy.Contains(h.GridB))
                continue;   // one partner at a time
            var no = GridMerge.Refuse(h.GridA, h.GridB) ?? (GridMerge.Overlaps(h.GridA, h.GridB, h.Fit) ? "their blocks would be inside each other" : null);
            if (no != null)
            {
                Rest(h, no);
                continue;
            }
            busy.Add(h.GridA);
            busy.Add(h.GridB);
            Holds.Add(h);
            Awake(h, true);
            Log.Write($"'{h.A.Grid}' and '{h.B.Grid}' take hold of each other ({(h.A.Large ? "large" : "small")} blocks, {distance:0.00} m apart).");
        }
    }

    private static (Block, Block) Key(Block a, Block b) => a.Id <= b.Id ? (a, b) : (b, a);

    private static void Rest(Hold h, string why)
    {
        var key = Key(h.A, h.B);
        Resting[key] = (_tick + (long)(Tuning.Current.RetryAfter * 60), why);
        if (_told.Add((key, why)))   // the same reason once, not every few seconds
            Log.Write($"'{h.A.Grid}' and '{h.B.Grid}' can't merge: {why}.");
    }

    private static readonly HashSet<((Block, Block), string)> _told = new();

    private static void Release(Hold h, string why)
    {
        Holds.Remove(h);
        if (!h.Joined)
            Awake(h, false);
        if (why.Length > 0)
            Log.Write($"The merge blocks let go: {why}.");
    }

    private static void Awake(Hold h, bool on)
    {
        foreach (var g in new[] { h.GridA, h.GridB })
            if (Alive(g.Entity))
                g.Entity.Get<GridPhysicsComponent>().SetAlwaysActive(on);
    }

    private static Body BodyOf(CubeGridComponent grid)
    {
        var data = grid.Entity.Data;
        var at = data.GetWorldTransform();
        var body = new Body { Position = at.Position, Orientation = at.Orientation };
        if (data.TryGet<RigidBodyMassProperties>(out var m) && m.InvMass > 0 && !GridMerge.IsStatic(grid) && data.TryGet<RigidBodyData>(out var v))
            (body.InvMass, body.Centre, body.Velocity, body.Spin) = (m.InvMass, m.CenterOfMass, v.LinearVelocity, v.AngularVelocity);
        return body;
    }

    private static void Write(CubeGridComponent grid, in Body body)
    {
        if (body.InvMass <= 0 || !body.Velocity.IsValid() || !body.Spin.IsValid())
            return;
        ref var v = ref grid.Entity.Data.GetWritePtr<RigidBodyData>();
        v.LinearVelocity = body.Velocity;
        v.AngularVelocity = body.Spin;
    }

    /// <summary>One tick of one pair. Returns why it ends, or null to go on.</summary>
    private static string? Work(Session server, Hold h)
    {
        var t = Tuning.Current;
        if (!Ready(h.A) || !Ready(h.B))
            return "a block was switched off, broken or removed";
        if (!ReferenceEquals(h.A.It.Grid, h.GridA) || !ReferenceEquals(h.B.It.Grid, h.GridB))
            return "a grid came apart";
        Face fa = Joint.FaceOf(h.A.It), fb = Joint.FaceOf(h.B.It);
        Body a = BodyOf(h.GridA), b = BodyOf(h.GridB);
        var (move, turn) = MergeMath.Error(a, b, fa, fb, h.Fit);
        if (move.Length() > (h.A.Large ? t.LargeReach : t.SmallReach) * 1.5f + 0.1f)
            return "they were pulled apart";
        if (move.Length() <= (h.A.Large ? t.LargeClose : t.SmallClose) && turn.Length() <= t.CloseAngle * MathF.PI / 180)
        {
            Merge(server, h);
            return "";
        }
        if (_tick - h.Since > t.GiveUpAfter * 60 || a.InvMass + b.InvMass <= 0)
        {
            Rest(h, a.InvMass + b.InvMass <= 0 ? "neither of them can move" : $"something is in the way ({move.Length():0.00} m and {turn.Length() * 180 / MathF.PI:0}° short)");
            return "";
        }
        MergeMath.Pull(ref a, ref b, fa.Middle, move, turn, t);
        Write(h.GridA, a);
        Write(h.GridB, b);
        return null;
    }

    private static void Merge(Session server, Hold h)
    {
        if ((GridMerge.Refuse(h.GridA, h.GridB) ?? (GridMerge.Overlaps(h.GridA, h.GridB, h.Fit) ? "their blocks would be inside each other" : null)) is { } no)
        {
            Rest(h, no);
            return;
        }
        var (from, to, fit) = (h.GridA, h.GridB, h.Fit);
        if (GridMerge.FirstStays(h.GridA, h.GridB))
        {
            var back = Quaternion.Conjugate(fit.Turn);
            (from, to, fit) = (h.GridB, h.GridA, new Fit(back, -(back * fit.Offset)));
        }
        string gone = from.DisplayName.ToString(), stays = to.DisplayName.ToString();
        int moved = from.CubeBlockStorage.CubeBlockCount, had = to.CubeBlockStorage.CubeBlockCount;
        Awake(h, false);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        // Keep the pair from being tried again at once if this fails.
        Resting[Key(h.A, h.B)] = (_tick + (long)(Tuning.Current.RetryAfter * 60), "");
        h.Joined = true;
        var moving = All.Where(k => ReferenceEquals(k.Value.It.Grid, from)).Select(k => k.Key).ToList();
        _pause = AfterFailedMerge;
        GridMerge.Join(server, from, to, fit);
        _pause = AfterMistake;
        // The blocks that moved are new ones now; the next scan finds them.
        foreach (var old in moving)
            All.Remove(old);
        Log.Write($"Merged: the {moved} blocks of '{gone}' joined the {had} of '{stays}', now '{to.DisplayName}' ({watch.Elapsed.TotalMilliseconds:0} ms).");
    }
}
