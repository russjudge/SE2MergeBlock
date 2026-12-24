using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Core;
using SE2Core;

namespace SE2MergeBlock.Game;

/// <summary>
/// The connection face. The blocks' definitions give it no mount points, so nothing can be built onto it. This one rule
/// adds the exception: two merge blocks of the same size, face to face and both switched on, hold each other.
/// The game asks it whenever it works out which blocks of a grid hang together, and splits off by itself what no longer does.
/// </summary>
internal static class Joint
{
    /// <summary>The middle of the connection face from the block's origin, which is the middle of one of its cells.</summary>
    private static float Top(CubeBlockComponent block) => 0.125f + (block.Definition.Guid == MergeBlocks.Large ? 1.25f : 0.25f);

    public static Face FaceOf(CubeBlockComponent block)
    {
        var at = block.Entity.Data.GetRelativeTransform();
        return new Face(at.Position + at.Orientation * new Vector3(0.125f, Top(block), 0.125f), at.Orientation * Vector3.UnitY);
    }

    /// <summary>Does its grid still have this block in its place?</summary>
    public static bool InGrid(CubeBlockComponent block) =>
        ReferenceEquals(block.Grid?.CubeBlockStorage.TryGetCubeBlock(CubeGridCoords.LocalToGrid(block.Entity.Data.GetRelativeTransform().Position)), block);

    /// <summary>The merge block that sits exactly face to face with this one on the same grid, on or off.</summary>
    public static PowerableBlockComponent? Partner(CubeBlockComponent block)
    {
        if (block.Grid is not { } grid)
            return null;
        var at = block.Entity.Data.GetRelativeTransform();
        var beyond = CubeGridCoords.LocalToGrid(at.Position + at.Orientation * new Vector3(0, Top(block) + 0.125f, 0));
        if (grid.CubeBlockStorage.TryGetCubeBlock(beyond) is not PowerableBlockComponent other || other.Definition.Guid != block.Definition.Guid || ReferenceEquals(other, block))
            return null;
        Face a = FaceOf(block), b = FaceOf(other);
        return Meet(a, b) ? other : null;
    }

    public static bool Meet(Face a, Face b) => (a.Middle - b.Middle).Length() < 0.05f && Vector3.Dot(a.Normal, b.Normal) < -0.99f;

    public static void Declare(Feature f) =>
        f.Postfix(typeof(CubeBlockComponent), "CanConnectBlock", typeof(Joint), nameof(CanConnectPostfix));

    /// <summary>Runs on any thread, for every pair of touching blocks: reads only, and leaves at once for other blocks.</summary>
    private static void CanConnectPostfix(CubeBlockComponent __instance, Base6Directions.Direction direction, ref bool __result)
    {
        if (__result || !MergeBlocks.IsOurs(__instance.Definition.Guid) || __instance is not PowerableBlockComponent { Enabled: true })
            return;
        if (__instance.BlockOrientation.TransformDirection(Base6Directions.Direction.Up) == direction && Partner(__instance) is { Enabled: true })
            __result = true;
    }
}
