// Usage: ModelBuilder <fbx folder> <output folder> <size in metres> <block name> [Game2 folder]
using System.Runtime.InteropServices;
using System.Runtime.Loader;

// lets the engine's physics run on its own, outside the game
AppContext.SetData("Keen.VRage.Library.UsePerExecutionContextSingletons", true);
AppContext.SetData("Keen.VRage.Library.DefaultMetadataContextAssemblies", "VRage.Core;VRage.Core.Game;VRage.Physics");
var game = args.Length > 4 ? args[4] : @"E:\SteamLibrary\steamapps\common\SpaceEngineers2\Game2";
AssemblyLoadContext.Default.Resolving += (c, n) => { var p = Path.Combine(game, n.Name + ".dll"); return File.Exists(p) ? c.LoadFromAssemblyPath(p) : null; };
AssemblyLoadContext.Default.ResolvingUnmanagedDll += (a, n) => { foreach (var f in new[] { n, n + ".dll", n.Replace(".dll", "") + "64.dll" }) if (NativeLibrary.TryLoad(Path.Combine(game, f), out var h)) return h; return 0; };
Environment.SetEnvironmentVariable("PATH", game + ";" + Environment.GetEnvironmentVariable("PATH"));
var size = float.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture);   // the block is a cube of this many metres
return Builder.Run(args[0], args[1], args[3], size / 2, 0.125f);
