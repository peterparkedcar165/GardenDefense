# Plant Growth soil bake

Bakes the ground of the Plant Growth screen (sky, the ten soil layers, bedrock, and the swaying Meadow grass on top) into two textures for Unity. The look comes from the Cowork mockup "Plant Growth roots mockup" (artifact 28eb4e16), which draws it in JavaScript on canvases. The bake runs the mockup's own drawing code on a small pixel canvas and saves the result, so the pngs are pixel identical to the page.

## What it reads

The mockup page saved in the vault: `Tommy's Life/80 Artifacts/data/Plant Growth roots mockup (28eb4e16) index.html` (another copy can be given with `--page`). From it, each run takes:

- the `ground` script: the game's Meadow grass sheet (8 frames across, GrassMeadow v1 to v8 down) and the dirt atlas (Path dirt, then the topsoil and subsoil recolours, 4 versions across), as png data urls
- the soil part of the page script, from the line `// --- soil ---` up to `function startGrass`: the constants (W, SKY, LH, BASE, H), STRATA, GV, bandPath, drawSoil and drawGrass

The code runs unchanged. Only the page bits around it are stood in for (document, Image, Path2D, the canvas). The stand in canvas does only what that code uses (hex colours, fillRect, clearRect, save, restore, clip with a Path2D, drawImage at the image's own size) and stops with an error if the mockup ever asks for something it cannot draw exactly like a browser, such as half pixels or slanted clip edges.

## What it writes

In `Assets/Resources/PlantGrowth/` (or the folder given with `--out`):

- `Soil.png`, 480 x 604, opaque: the soil canvas after `drawSoil()`
- `Grass.png`, 480 x 1088, transparent around the grass: the grass canvas for `grassF` 0 to 7, one under another. Frame f is rows f*136 to f*136+135 of the png, which are rows 0 to 135 of the grass canvas (`drawGrass` clears and draws only those rows: SKY + LH + 8). The grass sits at the same rows as in Soil.png, so frame f laid over the top 136 rows of the soil gives the page's picture. The game sways it at 7 fps.
- a `.meta` for each png, only when it has none yet, so the GUIDs stay: Default texture, Point filter, Clamp, no mipmaps, no compression, Non Power of 2 None, max size 2048, not readable.

A png whose pixels did not change is not rewritten, so Unity does not reimport it for nothing.

In a RawImage, frame f of Grass.png is `uvRect = (0, 1 - (f + 1) / 8, 1, 1 / 8)` (Unity counts v from the bottom).

## How to run

Node 22, no packages:

    node Tools/PlantGrowthSoil/bake.js
    node Tools/PlantGrowthSoil/bake.js --verify

`--verify` also renders a copy of the page in headless Microsoft Edge (with a few lines added inside its script that hand back the soil canvas and the grass canvas for each frame) and counts the pixels that differ from the bake. It should print 0 everywhere; if not, nothing is written and the run fails. Use `--edge <path to msedge.exe>` when Edge is somewhere else.

Other options: `--page <mockup html>`, `--out <folder>`.

Run it again whenever the mockup's soil or grass changes, then check the result in Unity.
