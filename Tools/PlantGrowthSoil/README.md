# Plant Growth soil bake

Bakes the ground of the Plant Growth screen (sky, the ten soil layers, bedrock, and the swaying Meadow grass on top) into two textures for Unity. The look comes from the Cowork mockup "Plant Growth roots mockup" (artifact 28eb4e16), which draws it in JavaScript on canvases. The bake runs the mockup's own drawing code on a small pixel canvas, so its picture is pixel identical to the page. Then `tiles.js` draws the tiled layers again at the plant's size (Tommy, 2026-12-24: 128 units a tile, 2 units a tile pixel like the plant standing on the grass, where the page's 4 times zoom made them 256; for a moment 64), and that is what the game gets.

## What it reads

The mockup page saved in the vault: `Tommy's Life/80 Artifacts/data/Plant Growth roots mockup (28eb4e16) index.html` (another copy can be given with `--page`). From it, each run takes:

- the `ground` script: the game's Meadow grass sheet (8 frames across, GrassMeadow v1 to v8 down) and the dirt atlas (Path dirt, then the topsoil and subsoil recolours, 4 versions across), as png data urls
- the soil part of the page script, from the line `// --- soil ---` up to `function startGrass`: the constants (W, SKY, LH, BASE, H), STRATA, GV, bandPath, drawSoil and drawGrass

The code runs unchanged. Only the page bits around it are stood in for (document, Image, Path2D, the canvas). The stand in canvas does only what that code uses (hex colours, fillRect, clearRect, save, restore, clip with a Path2D, drawImage at the image's own size) and stops with an error if the mockup ever asks for something it cannot draw exactly like a browser, such as half pixels or slanted clip edges.

## What it writes

In `Assets/Resources/PlantGrowth/` (or the folder given with `--out`):

- `Soil.png`, 1920 x 2416, opaque: the soil canvas after `drawSoil()`, each pixel made 4 by 4 (the screen's layout, 4 units an art pixel). Sky, hills, the stone layers (Levels 5 to 10) and the base keep the mockup's look. Levels 2 to 4 (dirt, topsoil, subsoil) are tiled again with the same dirt atlas tiles at 2 units a pixel, 128 by 128, rows starting 16 over each layer's top (the page's 4 art px), clipped to the same wavy edges (`bnd`, handed out of the mockup code). The worms are found by their colours and drawn back at 2 units a pixel, centred where the page's were.
- `Grass.png`, 1920 x 1728, transparent around the grass: 8 frames of 216 rows, one under another. Frame f is rows f*216 to f*216+215, and its top row is world row 312 (the grass's top at 320 less room for the blades). Each frame is the Meadow grass tile frame f, tiled at 128 from row 320 down to Level 2's wavy top, with the page's blade rule along the top at 2 units a pixel. The game sways it at 7 fps.
- which tile version goes in which cell is picked from a fixed seed (64), never the same as its left or upper neighbour, so every run gives the same pngs
- a `.meta` for each png, only when it has none yet, so the GUIDs stay: Default texture, Point filter, Clamp, no mipmaps, no compression, Non Power of 2 None, max size 4096, not readable.

`--mockup-size` writes the page's own pixels instead (Soil 480 x 604, Grass 480 x 1088 in frames of 136 rows from row 0), for comparing with the page; the game's screen expects the retiled versions. The tile size is `UNIT` in `tiles.js`.

A png whose pixels did not change is not rewritten, so Unity does not reimport it for nothing.

In a RawImage, frame f of Grass.png is `uvRect = (0, 1 - (f + 1) / 8, 1, 1 / 8)` (Unity counts v from the bottom).

## How to run

Node 22, no packages:

    node Tools/PlantGrowthSoil/bake.js
    node Tools/PlantGrowthSoil/bake.js --verify

`--verify` also renders a copy of the page in headless Microsoft Edge (with a few lines added inside its script that hand back the soil canvas and the grass canvas for each frame) and counts the pixels that differ from the bake. It should print 0 everywhere; if not, nothing is written and the run fails. Use `--edge <path to msedge.exe>` when Edge is somewhere else.

`--verify` checks the page sized bake, before `tiles.js` runs.

Other options: `--page <mockup html>`, `--out <folder>`, `--mockup-size`.

Run it again whenever the mockup's soil or grass changes, then check the result in Unity.
