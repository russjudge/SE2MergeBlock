using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Pilotable;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.Physicss;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Extensions;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.DCS.Serialization;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using SE2Core;

namespace SE2MergeBlock.Game;

/// <summary>
/// Turns two grids into one: grid A's blocks are written down as they are (contents, settings, damage, build progress),
/// grid A is closed, and the same blocks are spawned into grid B in their new places. It is what the game itself does
/// for undo and for splitting grids. Server thread only.
/// </summary>
internal static class GridMerge
{
    public static bool IsStatic(CubeGridComponent g) => g.Entity.Get<GridPhysicsComponent>().GridMotionType == BodyArgs.Motion.Static;

    public static double Mass(CubeGridComponent g) => g.Entity.Data.TryGet<RigidBodyMassProperties>(out var m) && m.InvMass > 0 ? 1.0 / m.InvMass : 0;

    /// <summary>More blocks is larger; with as many blocks, the heavier one.</summary>
    public static bool IsLarger(CubeGridComponent a, CubeGridComponent b)
    {
        int x = a.CubeBlockStorage.CubeBlockCount, y = b.CubeBlockStorage.CubeBlockCount;
        return x != y ? x > y : Mass(a) > Mass(b);
    }

    private static bool HasPilot(CubeGridComponent g)
    {
        foreach (var block in g.CubeBlockStorage.GetAllCubeBlocks())
            if (block != null && block.Entity.Components.OfType<SeatComponent>().Any(s => s.HasPilot))
                return true;
        return false;
    }

    /// <summary>Which grid stays and takes the other one in: one that can't move, else the one somebody flies, else the larger.</summary>
    public static bool FirstStays(CubeGridComponent a, CubeGridComponent b)
    {
        bool sa = IsStatic(a), sb = IsStatic(b);
        if (sa != sb)
            return sa;
        bool pa = HasPilot(a), pb = HasPilot(b);
        return pa != pb ? pa : IsLarger(a, b);
    }

    /// <summary>Why these two may not become one grid, or null.</summary>
    public static string? Refuse(CubeGridComponent a, CubeGridComponent b)
    {
        if (a.GridGraphHandler.GetAllConnectedEntities(a.Entity).Contains(b.Entity))
            return "they are already joined by a rotor, hinge, piston, connector or magnetic plate";
        var x = a.Entity.TryGet<OwnershipComponent>()?.Owner;
        var y = b.Entity.TryGet<OwnershipComponent>()?.Owner;
        return Equals(x, y) ? null : "they have different owners";
    }

    /// <summary>Would a block of A end up inside a block of B?</summary>
    public static bool Overlaps(CubeGridComponent a, CubeGridComponent b, Fit fit)
    {
        var offset = Vector3I.Round(fit.Offset / MergeMath.Cell);
        Vector3I Move(Vector3I cell) => Vector3I.Round(fit.Turn * new Vector3(cell.X, cell.Y, cell.Z)) + offset;
        foreach (var block in a.CubeBlockStorage.GetAllCubeBlocks())
        {
            if (block == null)
                continue;
            foreach (var cells in block.GetTransformedOccupiedCellGroups())
            {
                Vector3I min = Move(cells.Min), max = Move(cells.Max);
                Vector3I.MinMax(ref min, ref max);
                if (!b.IsAreaEmpty(new BoundingBoxI(min, max)))
                    return true;
            }
        }
        return false;
    }

    private sealed record Group(Guid Id, string Name, bool Shown, List<Entity> Blocks, List<Group> Inner);

    private static Group Remember(GridGroup g) => new(g.Id, g.DisplayName, g.ShowInTerminal, g.Blocks.ToList(), g.SubGroups.Select(Remember).ToList());

    /// <summary>Moves every block of A into B. Returns A's blocks that B now has: old entity to new entity.</summary>
    public static Dictionary<Entity, Entity> Join(Session server, CubeGridComponent a, CubeGridComponent b, Fit fit)
    {
        var name = IsLarger(a, b) ? a.DisplayName : b.DisplayName;
        // The smaller one's merge blocks remember what it was called, for when the grids part again.
        bool aIsSmaller = !IsLarger(a, b);
        var tag = new Tag(Guid.NewGuid().ToString("N")[..8], (aIsSmaller ? a : b).DisplayName.ToString());
        var blocks = new List<Entity>();
        foreach (var block in a.CubeBlockStorage.GetAllCubeBlocks())
            if (block != null)
                blocks.Add(block.Entity);
        var ours = blocks.ToHashSet();
        var groups = a.Entity.TryGet<CubeGridGroupsComponent>()?.RootGroups.Select(Remember).ToList() ?? [];

        // Whatever the blocks refer to outside grid A stays what it is (a pilot, the ship on a rotor); A itself becomes B.
        var others = new Dictionary<Entity, Entity> { [a.Entity] = b.Entity };
        bool Wanted(Entity e, bool _)
        {
            if (ReferenceEquals(e, a.Entity) || ours.Contains(e))
                return true;
            for (var up = e.TryGet<HierarchyComponent>()?.Parent; up != null; up = up.TryGet<HierarchyComponent>()?.Parent)
                if (ours.Contains(up))
                    return true;   // a part of one of the blocks
            others.TryAdd(e, e);
            return true;
        }
        var written = new EntityBundle();
        server.EntitySerializer.Serialize(blocks.ToArray().AsSpan(), written, Wanted, new GameEntitySerializer.BundleSerializationParameters { SkipReferencedEntitiesSerialization = true });
        if (written.Roots != blocks.Count)
            throw new InvalidOperationException($"{blocks.Count} blocks, but {written.Roots} were written down");
        var old = written.Entities.Take(written.Roots).ToList();
        var bundle = written.CloneBundle(new EntityCloningContext(others));

        var parents = new Dictionary<Entity, Entity>();
        for (int i = 0; i < bundle.Roots; i++)
        {
            var builder = bundle.Builders[i];
            ref var at = ref builder.OB<ChildTransformComponent, ChildTransformComponentObjectBuilder>().Transform;
            at = new RelativeTransform(Snap(fit.Turn * at.Position + fit.Offset), Quaternion.Normalize(fit.Turn * at.Orientation));
            // a rotor that had lost its top must not get a new one from this
            if (builder.TryGetOB<ToppedMechanicalBlockComponent, ToppedMechanicalBlockObjectBuilder>() is { } topped)
                topped.AttachSpawnTopOnSpawn = false;
            if (aIsSmaller && old[i]?.TryGet<CubeBlockComponent>() is { } itself && MergeBlocks.IsOurs(itself.Definition.Guid))
                builder.DebugName = Names.Add(builder.DebugName, tag);
            parents.Add(bundle.Entities[i] ?? throw new InvalidOperationException("a block without an entity"), b.Entity);
        }
        // If anything goes wrong once A is gone, this copy of it brings it back.
        var backup = Backup(server, a);
        var remember = aIsSmaller ? [] : Parting.MergeBlocksOf(b);

        server.MarkEntityForClose(a.Entity);
        Entity[] spawned;
        try
        {
            spawned = server.Get<IEntitySpawner>().SpawnBundle(new GameEntitySerializer.BundleInitArgs { Bundle = bundle, EntityParents = parents });
        }
        catch (Exception)
        {
            Log.Write($"The blocks of '{a.DisplayName}' couldn't be added to '{b.DisplayName}', so that grid is put back as it was.");
            server.Get<IEntitySpawner>().SpawnBundle(backup);
            throw;
        }
        b.DisplayName = name;
        foreach (var block in remember)
            Parting.Add(block.Entity, tag);

        var now = new Dictionary<Entity, Entity>();
        for (int i = 0; i < spawned.Length; i++)
            if (old[i] is { } was)
                now[was] = spawned[i];
        try
        {
            if (b.Entity.TryGet<CubeGridGroupsComponent>() is { } list)
                foreach (var g in groups)
                    if (Restore(g, now) is { } moved)
                        list.AddNewGroup(moved);
        }
        catch (Exception e)
        {
            Log.Write($"The block groups didn't all come along: {e.Message}");   // the merge itself is done
        }
        return now;
    }

    /// <summary>Block positions are whole cells; this keeps rounding errors from adding up over many merges.</summary>
    private static Vector3 Snap(Vector3 v) => new Vector3(MathF.Round(v.X / MergeMath.Cell), MathF.Round(v.Y / MergeMath.Cell), MathF.Round(v.Z / MergeMath.Cell)) * MergeMath.Cell;

    private static GridGroup? Restore(Group g, Dictionary<Entity, Entity> now)
    {
        var made = new GridGroup { Id = g.Id, DisplayName = g.Name, ShowInTerminal = g.Shown };
        made.Blocks.AddRange(g.Blocks.Where(now.ContainsKey).Select(e => now[e]));
        foreach (var inner in g.Inner)
            if (Restore(inner, now) is { } sub)
            {
                sub.ParentGroup = made;
                made.SubGroups.Add(sub);
            }
        return made.Blocks.Count + made.SubGroups.Count > 0 ? made : null;   // the game refuses empty groups
    }

    /// <summary>The whole grid, the way the game writes it down when it splits one.</summary>
    private static EntityBundle Backup(Session server, CubeGridComponent grid)
    {
        var others = new Dictionary<Entity, Entity>();
        var bundle = new EntityBundle();
        server.EntitySerializer.Serialize(grid.Entity, bundle, (e, _) =>
        {
            for (Entity? up = e; up != null; up = up.TryGet<HierarchyComponent>()?.Parent)
                if (ReferenceEquals(up, grid.Entity))
                    return true;
            others.TryAdd(e, e);
            return true;
        }, new GameEntitySerializer.BundleSerializationParameters { SkipReferencedEntitiesSerialization = true });
        return bundle.CloneBundle(new EntityCloningContext(others));
    }
}
