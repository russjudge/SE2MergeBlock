# Change log

What changed with each commit, newest first. Changes that are not in a commit yet are under "Not committed yet".
A commit can't contain its own id, so the newest entry gets its id with the next update of this file.

## Not committed yet

- Added this change log.

## 2026-12-24 - Add project files (`d829e9d`)

First version of the plugin in the repository. It includes the changes made after the first test in the game.

The plugin:

- Merge Block in two sizes, 2.5 m and 0.5 m, each 1x1x1, with its own models (including damaged ones), icons and
  recipes.
- Two switched-on Merge Blocks of the same size pull their ships into line and make them one grid when their
  connection faces are within 1 m (large) or 0.25 m (small). The grid gets the name of the larger one.
- Switching either block off parts the grids again, unless they are also joined somewhere else.
- Nothing can be built onto the connection face. It only connects to another Merge Block.
- Whether a block is on or off is saved with the world, and so is a merged grid.
- `tuning.json` for the reach, the pull and the time until the blocks give up. Changes apply while the game runs.
- `launch.cmd` to start the game with the plugin, and scripts to build, deploy and package it.
- The Blender files and the scripts that make the models, icons and block definitions, in `Art\`.
- README.

Changed after the first test in the game:

- Indicator: yellow while the block is ready to connect, green while it is connected, red while it is off or too
  damaged to connect. The yellow light has its own material, `MergeBlock_LightYellow.def`.
- When the grids part, the smaller one gets back the name it had before the merge, or "Grid" if none is on record.
  The names are saved with the blocks, so this also works after loading a save (`Names.cs`, `Game\Parting.cs`).
- Fixed an error that could stop all merging for about a minute after a block or grid was removed.
- The log says so when a grid stays in one piece because its halves are also joined somewhere else.

## 2026-12-24 - Add .gitattributes (`12d2bf7`)

- Set up the repository.
