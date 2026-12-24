using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.CoreData;
using Keen.VRage.Library.Mathematics;
using SE2Core;

namespace SE2MergeBlock.Game;

/// <summary>
/// Gives grids their names back when a merged grid comes apart. The game says when it has split a grid (its own signal,
/// subscribed to per grid that has a merge block); the renaming waits a few ticks, until both halves are complete.
/// </summary>
internal static class Parting
{
    private const int Wait = 3;
    private static readonly HashSet<CubeGridComponent> Watched = new();
    private static readonly List<(Entity From, Entity Piece)> New = new();
    private static readonly List<(Entity From, List<Entity> Pieces, long At)> Waiting = new();

    public static void Leave()
    {
        Watched.Clear();
        Waiting.Clear();
        lock (New)
            New.Clear();
    }

    public static bool Alive(Entity? e) => e?.CompositionData != null && e.Data.Scene is { } scene && scene.IsEntityAlive(e.DEntity) && !e.Data.Has<StagingTag>();

    public static void Watch(CubeGridComponent grid)
    {
        if (Watched.Add(grid))
            CubeGridComponent.SplitGridSpawnedSignal.Subscribe(grid.Entity, OnSplit);
    }

    /// <summary>In the middle of the game's own work on the grid: only takes note.</summary>
    private static void OnSplit(Entity from, Entity piece)
    {
        lock (New)
            New.Add((from, piece));
    }

    public static void Tick(long tick)
    {
        lock (New)
            if (New.Count > 0)
            {
                foreach (var g in New.GroupBy(n => n.From))
                    Waiting.Add((g.Key, g.Select(n => n.Piece).Distinct().ToList(), tick + Wait));
                New.Clear();
            }
        for (int i = Waiting.Count - 1; i >= 0; i--)
        {
            var w = Waiting[i];
            if (tick < w.At)
                continue;
            Waiting.RemoveAt(i);
            Name(w.Pieces.Prepend(w.From).Where(Alive).Select(e => e.TryGet<CubeGridComponent>()).OfType<CubeGridComponent>().ToList());
        }
        Watched.RemoveWhere(g => !Alive(g.Entity));
    }

    public static List<Tag> TagsOf(Entity block) => Names.Read(block.DebugName).Tags;

    private static void Label(Entity block, string label) => block.Data.GetWritePtr<DebugName>() = label;

    public static void Add(Entity block, Tag tag) => Label(block, Names.Add(block.DebugName, tag));

    public static List<CubeBlockComponent> MergeBlocksOf(CubeGridComponent grid)
    {
        var found = new List<CubeBlockComponent>();
        foreach (var b in grid.CubeBlockStorage.GetAllCubeBlocks())
            if (b != null && MergeBlocks.IsOurs(b.Definition.Guid) && Alive(b.Entity))
                found.Add(b);
        return found;
    }

    private static void Name(List<CubeGridComponent> grids)
    {
        if (grids.Count < 2)
            return;
        // The halves still count their places from the same point, so two blocks that held each other still meet there.
        var blocks = grids.Select(g => MergeBlocksOf(g).Select(b => (Block: b, Face: Joint.FaceOf(b), Tags: TagsOf(b.Entity))).ToList()).ToList();
        var pieces = grids.Select((g, i) => new Names.Piece(g.CubeBlockStorage.CubeBlockCount, blocks[i].Select(b => b.Tags).ToList(),
            (from mine in blocks[i]
             from theirs in blocks.Where((_, k) => k != i).SelectMany(l => l)
             where mine.Block.Definition.Guid == theirs.Block.Definition.Guid && Joint.Meet(mine.Face, theirs.Face)
             select (mine.Tags, theirs.Tags)).ToList())).ToList();
        if (pieces.All(p => p.Joints.Count == 0 && p.Blocks.All(b => b.Count == 0)))
            return;   // came apart somewhere else, nothing to do with merging
        string before = grids[0].DisplayName.ToString();
        var names = Names.Decide(pieces);
        var used = names.Select(n => n.Used).OfType<string>().ToHashSet();
        for (int i = 0; i < grids.Count; i++)
        {
            if (names[i].Name is { } name)
                grids[i].DisplayName = name;
            foreach (var b in blocks[i])
                if (Names.Left(b.Tags, names[i].Used, used) is var left && left.Count != b.Tags.Count)
                    Label(b.Block.Entity, Names.Write(Names.Read(b.Block.Entity.DebugName).Label, left));
        }
        Log.Write($"'{before}' came apart: " + string.Join(", ", grids.Select((g, i) => $"'{g.DisplayName}' ({pieces[i].Size} blocks{(names[i].Name == null ? "" : names[i].Used == null ? ", no earlier name known" : ", its earlier name")})")) + ".");
    }
}
