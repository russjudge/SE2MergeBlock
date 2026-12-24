using Keen.VRage.DCS.Scenes;
using SE2Core;

namespace SE2MergeBlock.Game;

/// <summary>
/// The plugin's features and every game hook/member each one needs. SE2Core checks everything exists before
/// patching, then patches only complete features (one ON/OFF log line each).
///
///   Block     - the two Merge Blocks, added to the game's world definitions as they load.
///   JointRule - two switched-on merge blocks hold each other face to face.
///   Merging   - the server tick that pulls two grids together, joins them and lets them split.
///   Indicator - the client tick that shows the lights green, yellow or red.
/// </summary>
[FeatureDeclarations]
internal static class Hooks
{
    public static Feature Block = null!, JointRule = null!, Merging = null!, Indicator = null!;

    public static void Declare()
    {
        Block = Feature.Define("Merge Block blocks", MergeBlocks.Declare);
        JointRule = Feature.Define("Connection face", Joint.Declare, Block);
        Merging = Feature.Define("Merging", f => f.Prefix(typeof(Scene), "Tick", typeof(Hooks), nameof(SceneTickPrefix)), JointRule);
        Indicator = Feature.Define("Indicator lights", f => f.Postfix(typeof(Scene), "Tick", typeof(Hooks), nameof(SceneTickPostfix)), Block);
    }

    /// <summary>Engine thread, 1 Hz (called by the plugin's pump).</summary>
    public static void Tick()
    {
        var file = Path.Combine(Path.GetDirectoryName(typeof(Hooks).Assembly.Location) ?? AppContext.BaseDirectory, "tuning.json");
        if (Tuning.Refresh(file) is { } news)
            Log.Write(news);
        if (Sessions.Server == null || !Merging.On)
            MergeServer.Leave();
        if (Sessions.Client == null || !Indicator.On)
            Lights.Leave();
    }

    /// <summary>Every scene tick (client, server and others). Must stay cheap for scenes that aren't ours.</summary>
    private static void SceneTickPrefix(Scene __instance)
    {
        var server = Sessions.Server;
        if (server != null && ReferenceEquals(__instance, server.Scene))
            Merging.Run(() => MergeServer.Tick(server));
    }

    private static void SceneTickPostfix(Scene __instance)
    {
        var client = Sessions.Client;
        if (client != null && ReferenceEquals(__instance, client.Scene))
            Indicator.Run(() => Lights.Tick(client));
    }
}
