# SE2MergeBlock

Space Engineers 2 prototype plugin: Merge Blocks that turn two ships into one grid, and back into two.

## Before you run it

This is a prototype plugin, not part of the game. A plugin is code that runs inside Space
Engineers 2 with the same access to your PC as any program you start, and it is not signed or
checked by anyone. Only run it if you trust the person who gave you this zip, and back up any
save you care about first.

## Try it

1. Unzip anywhere (or use the project folder after building it, see below).
2. Double-click `launch.cmd`. It finds Space Engineers 2 through Steam and starts it with the plugin.
   If it can't find Steam, run `.\find-game.ps1 -SteamDir "<folder containing steam.exe>"` once in PowerShell
   (in the project folder: `.\tools\find-game.ps1`).
3. Load a world. In the build menu the Merge Block is with the parking blocks (connector, landing gear),
   in two sizes: 2.5 m and 0.5 m.
4. Put one on each of two ships, with the **connection face** pointing outwards: the side with the round
   lock, that the yellow arrows point to. Bring the two faces together.

Prefer starting from Steam? Add this to the game's Launch Options instead:
`-plugins:"C:\full\path\to\SE2MergeBlock.dll"`

## What it does

- **Merging**: two finished, switched-on Merge Blocks of the same size take hold of each other when their
  connection faces are within 1 m (large) or 0.25 m (small) and look roughly at each other (45°). They pull the
  ships into line, to the nearest quarter turn, and the two grids become one. It gets the name of the larger grid
  (the one with more blocks).
- **Parting**: switch either block off (terminal, toolbar or control panel). If nothing else holds the two halves
  together they are two grids again, and the smaller one gets back the name it had before the merge. They move apart freely. If they are also joined somewhere else, they stay one.
- **Connection face**: nothing can be built onto it. The other five sides attach like any block.
- **Indicator**: the ring in the lock and the strips round the sides are **yellow** while the block is ready to connect, **green**
  while it is connected to another Merge Block, and **red** while it is off (or too damaged to connect).
- **Saving**: whether a block is on or off is saved with the world, and so is a merged grid.
- **Power**: none, so an empty battery never drops half your ship.
- **Parts**: small: 2 construction components, 1 steel tube, 1 motor, 1 electronic parts. Large: 10 construction components,
  12 steel tubes, 6 steel plates, 2 heavy-duty plates, 4 motors, 2 electronic parts. No research needed.

## Keys

None. The blocks work by themselves and with the game's own on/off switch.

## Known limits

- Let the Merge Block stick out a little. Ordinary blocks that end up touching across the joint also attach
  to each other, and then switching the Merge Block off doesn't part the ships.
- Ships merged with the first version of this plugin have no earlier name on record: after parting, the smaller one is called "Grid".
- Names are given back when the grids part at a Merge Block that is still there. If it is ground down or destroyed instead, the names may stay as they are.
- Two ships already joined by a rotor, hinge, piston, connector or locked magnetic plate don't merge, and neither do
  ships with different owners, or ships whose blocks would end up inside each other. The plugin's log says why.
- Dents on the ship that moves into the other grid may be smoothed out by merging. Merging a very large ship can make the game pause for a moment.
- If you load a world without the plugin, its Merge Blocks are missing and what they held together falls apart.
- Prototype: single player only.
- Built against Space Engineers 2 4.1.1.97 (Steam). A game update can break it.

## Tuning

Reach, pull strength and the time until the blocks give up can be changed while the game runs: put a `tuning.json`
beside `SE2MergeBlock.dll`, for example `{"LargeReach": 2, "MaxPullSpeed": 1.5}`. The names are in `Tuning.cs`.

## Logs

- Plugin: `%APPDATA%\SpaceEngineers2\MergeBlock\`
- Game: `%APPDATA%\SpaceEngineers2\Temp\Logs\` (search for "Plugin NOT loaded" if nothing happens)

## Third-party

Uses [Harmony](https://github.com/pardeike/Harmony) (`0Harmony.dll`), MIT licence - see
`0Harmony-LICENSE.txt`.

## Build from source

`run-game.ps1` builds, deploys a copy to `bin\Deploy` and launches the game; `launch.cmd` launches the last build.
`package.ps1` makes the shareable zip in `dist\`.

The block's look is in `Art\`: `build_merge.py` models it in Blender, `ModelBuilder` turns the result into the game's
model format, `make_icon.py` makes the icons and `make_definitions.py` writes the definitions in `Content\`.
