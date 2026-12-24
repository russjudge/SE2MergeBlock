using System.Collections.Immutable;
using Keen.Game2.Client.WorldObjects.CubeBlocks.Render;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core.Game.Extensions;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Core.Model;
using Keen.VRage.Core.Render.Materials;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Materials;
using SE2Core;

namespace SE2MergeBlock.Game;

/// <summary>
/// The indicator: the lights on the block. Green: connected to another merge block. Yellow: ready to connect.
/// Red: switched off, or too damaged to connect. Runs on the client's tick; the renderer remembers the choice when the block's model changes (built, damaged).
/// </summary>
internal static class Lights
{
    private const int Every = 6;
    /// <summary>What Blender calls the lights' material, which is also the name of that part of the model.</summary>
    private static readonly StringId Part = StringId.Get("EmissiveGreen");
    private static readonly Guid Green = new("78f2cbaa-112e-4068-99e7-c146d4da58f2"), Red = new("a68b9acc-bcaa-4023-9a26-10df67be55ca"),
        Yellow = new("7d2e9b40-5c13-4fa8-8e67-3a91c4f00010");
    private static readonly object Key = new();

    private enum Light { Red, Yellow, Green }

    private static readonly Dictionary<PowerableBlockComponent, Light> Shown = new();
    private static readonly Dictionary<ResourceHandle<ModelAsset>, ImmutableArray<MeshPartMaterialPair>>?[] Looks = new Dictionary<ResourceHandle<ModelAsset>, ImmutableArray<MeshPartMaterialPair>>?[3];
    private static readonly HashSet<Light> Told = new();
    private static Session? _session;
    private static long _tick;

    public static void Leave()
    {
        if (_session == null)
            return;
        _session = null;
        Shown.Clear();
        Told.Clear();
        Array.Clear(Looks);
    }

    public static void Tick(Session client)
    {
        if (!ReferenceEquals(client, _session))
        {
            Leave();
            _session = client;
            Looks[(int)Light.Red] = Look(Red);
            Looks[(int)Light.Yellow] = Look(Yellow);
            Looks[(int)Light.Green] = Look(Green);
        }
        if (_tick++ % Every != 0 || Looks.Contains(null))
            return;
        var seen = new HashSet<PowerableBlockComponent>();
        foreach (var e in client.GetEntitiesOfType<PowerableBlockComponent>())
        {
            var block = e.TryGet<PowerableBlockComponent>();
            if (block?.Definition == null || !MergeBlocks.IsOurs(block.Definition.Guid) || !Parting.Alive(e))
                continue;
            seen.Add(block);
            var light = !block.Enabled || !block.Functional ? Light.Red : Joint.Partner(block) is { Enabled: true, Functional: true } ? Light.Green : Light.Yellow;
            if (Shown.TryGetValue(block, out var was) && was == light || e.TryGet<BlockRenderComponent>() is not { } render)
                continue;
            render.SetMaterialReplacements(Key, Looks[(int)light]!);
            if (Told.Add(light))
                Log.Write($"First {light.ToString().ToLowerInvariant()} indicator set.");
            Shown[block] = light;
        }
        if (Shown.Count > seen.Count)
            foreach (var gone in Shown.Keys.Where(b => !seen.Contains(b)).ToList())
                Shown.Remove(gone);
    }

#pragma warning disable CS8631 // the game's own signature says "not null" but gives null when there is none
    private static Dictionary<ResourceHandle<ModelAsset>, ImmutableArray<MeshPartMaterialPair>>? Look(Guid material)
    {
        if (!Singleton<DefinitionManager>.Instance.TryGetDefinition(material, out MaterialDefinition? light) || light is null)
        {
            Log.Write($"The game's light material {material} is gone, so the indicator stays green.");
            return null;
        }
        ImmutableArray<MeshPartMaterialPair> parts = [new MeshPartMaterialPair(Part, light)];
        return MergeBlocks.Models.ToDictionary(g => new ResourceHandle<ModelAsset>(g), _ => parts);
    }
}
