// the ground's tiles at the plant's size (Tommy, 2026-12-24: first "64x64 per tile", then "128x128 now since we upped the
// plant pixels to 128", the plant on the grass being drawn at 2 units a pixel like its card). the mockup draws its 480 art
// px wide ground with 64 px tiles and the screen shows it at 4 units a pixel, so a tile came out 256 across. this step
// keeps the screen's layout (1920 by 2416 units, the same wavy layer edges, the same depths) but draws the tiled layers
// again at UNIT units a tile pixel (2: a tile 128 across):
//   Soil.png  1920 x 2416: the mockup's exact soil, every pixel made 4 by 4 (sky, hills, the stone layers and the base
//             keep the mockup's look), then the dirt, topsoil and subsoil layers (Levels 2 to 4) tiled again with the
//             same 64 px dirt tiles, clipped to the same wavy edges, and the worms drawn back on top at UNIT a pixel
//   Grass.png 1920 x (8 frames of frameH): the Meadow grass (Level 1) tiled the same way, clipped to the layer's wavy
//             bottom, with the mockup's grass blades along the top at UNIT a pixel; frame f starts at row f * frameH, and
//             the frame's top row is world row grassTop
// which tile version goes where is picked once, from a fixed seed, never the same as its left or upper neighbour

// SCALE: units a mockup art pixel (the screen's layout); UNIT: units a tile pixel; CELL: units a tile
const SCALE = 4, TILE = 64, UNIT = 2, CELL = TILE * UNIT, OUT_SEED = 64;
// room over the tallest grass blade (the blades reach 4 pixels, 8 units, up from the grass's top at world row 320)
const GRASS_TOP_MARGIN = 8;
const WORM_COLOURS = ['#c97a7a', '#a85e5e'];

function hex(c) {
  return [parseInt(c.slice(1, 3), 16), parseInt(c.slice(3, 5), 16), parseInt(c.slice(5, 7), 16), 255];
}

function dataUrlBytes(url) {
  const comma = url.indexOf(',');
  if (comma < 0 || !/;base64$/.test(url.slice(0, comma))) throw new Error('a mockup texture is not a base64 data url');
  return Buffer.from(url.slice(comma + 1), 'base64');
}

// the mockup's own generator (Park and Miller), here only for the tile picks
function generator(seed) {
  let s = seed;
  return () => (s = (s * 48271) % 2147483647) / 2147483647;
}

// rows of tile versions, none the same as the one to its left or above it
function picks(rows, cols, versions, r) {
  const grid = [];
  for (let y = 0; y < rows; y++) {
    const row = [];
    for (let x = 0; x < cols; x++) {
      let v, tries = 0;
      do { v = Math.floor(r() * versions); tries++; }
      while (tries < 50 && ((x > 0 && row[x - 1] === v) || (y > 0 && grid[y - 1][x] === v)));
      row.push(v);
    }
    grid.push(row);
  }
  return grid;
}

// source over, the way a canvas puts a texture pixel down
function put(dst, di, src, si) {
  const a = src[si + 3];
  if (a === 0) return;
  if (a === 255) {
    dst[di] = src[si]; dst[di + 1] = src[si + 1]; dst[di + 2] = src[si + 2]; dst[di + 3] = 255;
    return;
  }
  const k = a / 255, da = dst[di + 3] / 255, oa = k + da * (1 - k);
  for (let c = 0; c < 3; c++) dst[di + c] = Math.round((src[si + c] * k + dst[di + c] * da * (1 - k)) / oa);
  dst[di + 3] = Math.round(oa * 255);
}

function tiles(r, decodePng) {
  const { W, H, SKY, LH, bnd, soil, page } = r;
  const ground = JSON.parse(page.groundJson);
  const grassAtlas = decodePng(dataUrlBytes(ground.grass)), dirtAtlas = decodePng(dataUrlBytes(ground.dirt));
  if (grassAtlas.width !== 8 * TILE || grassAtlas.height !== 8 * TILE) throw new Error('the grass sheet is ' + grassAtlas.width + ' x ' + grassAtlas.height + ', not 8 by 8 tiles');
  if (dirtAtlas.width !== 4 * TILE || dirtAtlas.height !== 3 * TILE) throw new Error('the dirt atlas is ' + dirtAtlas.width + ' x ' + dirtAtlas.height + ', not 4 by 3 tiles');
  const OW = W * SCALE, OH = H * SCALE, cols = OW / CELL;
  if (OW % CELL) throw new Error('the ground is ' + OW + ' wide, not a whole number of tiles');
  const rand = generator(OUT_SEED);
  const top = (k, px) => SKY + k * LH + bnd[k][px];

  // the exact soil, each pixel 4 by 4
  const out = new Uint8Array(OW * OH * 4);
  for (let y = 0; y < H; y++) {
    const line = new Uint8Array(OW * 4);
    for (let x = 0; x < W; x++) {
      const si = (y * W + x) * 4;
      for (let i = 0; i < SCALE; i++) line.set(soil.data.subarray(si, si + 4), (x * SCALE + i) * 4);
    }
    for (let i = 0; i < SCALE; i++) out.set(line, (y * SCALE + i) * OW * 4);
  }

  // the worms: the worm coloured pixels of Levels 2 to 4 that the mockup's own dirt tile there doesn't have
  const worm = [];
  const wormRgb = WORM_COLOURS.map(hex);
  for (let k = 1; k <= 3; k++) {
    for (let px = 0; px < W; px++) {
      for (let y = top(k, px); y < top(k + 1, px); y++) {
        const si = (y * W + px) * 4, d = soil.data;
        if (!wormRgb.some(c => d[si] === c[0] && d[si + 1] === c[1] && d[si + 2] === c[2])) continue;
        const ax = ((Math.floor(px / TILE) + k - 1) % 4) * TILE + (px % TILE), ay = (k - 1) * TILE + (y - (SKY + k * LH - 4));
        const ai = (ay * dirtAtlas.width + ax) * 4, a = dirtAtlas.data;
        if (a[ai] === d[si] && a[ai + 1] === d[si + 1] && a[ai + 2] === d[si + 2]) continue;
        worm.push([px, y, si]);
      }
    }
  }

  // Levels 2 to 4 tiled again: rows of tiles from 16 over the layer's top (the mockup's 4 art px), clipped to its edges
  for (let k = 1; k <= 3; k++) {
    const y0 = (SKY + k * LH) * SCALE - 16;
    let bottom = 0;
    for (let px = 0; px < W; px++) bottom = Math.max(bottom, top(k + 1, px) * SCALE);
    const grid = picks(Math.ceil((bottom - y0) / CELL), cols, 4, rand);
    for (let X = 0; X < OW; X++) {
      const px = Math.floor(X / SCALE);
      for (let Y = top(k, px) * SCALE; Y < top(k + 1, px) * SCALE; Y++) {
        const ty = Y - y0;
        if (ty < 0) throw new Error('layer ' + (k + 1) + ' starts above its first tile row');
        const v = grid[Math.floor(ty / CELL)][Math.floor(X / CELL)];
        const tx = Math.floor((X % CELL) / UNIT), tyIn = Math.floor((ty % CELL) / UNIT);
        const ai = (((k - 1) * TILE + tyIn) * dirtAtlas.width + v * TILE + tx) * 4;
        put(out, (Y * OW + X) * 4, dirtAtlas.data, ai);
      }
    }
  }
  // each worm at UNIT a pixel too, like the tiles it lies in, centred where the mockup's bigger one was
  // (the worms are told apart by a gap of more than 20 art px between their pixels)
  const worms = [];
  for (const p of worm.slice().sort((a, b) => a[0] - b[0])) {
    const last = worms[worms.length - 1];
    if (last && p[0] - last[last.length - 1][0] <= 20) last.push(p); else worms.push([p]);
  }
  for (const w of worms) {
    const xs = w.map(p => p[0]), ys = w.map(p => p[1]);
    const minX = Math.min(...xs), minY = Math.min(...ys), wide = Math.max(...xs) - minX + 1, tall = Math.max(...ys) - minY + 1;
    const ox = minX * SCALE + Math.floor((wide * SCALE - wide * UNIT) / 2), oy = minY * SCALE + Math.floor((tall * SCALE - tall * UNIT) / 2);
    for (const [px, y, si] of w)
      for (let j = 0; j < UNIT; j++)
        for (let i = 0; i < UNIT; i++)
          out.set(soil.data.subarray(si, si + 4), ((oy + (y - minY) * UNIT + j) * OW + ox + (px - minX) * UNIT + i) * 4);
  }

  // the grass: Level 1 from the grass's top (world row 320) down to Level 2's wavy top, the blades along its top
  const grassY = SKY * SCALE, grassTop = grassY - GRASS_TOP_MARGIN;
  let grassBottom = 0;
  for (let px = 0; px < W; px++) grassBottom = Math.max(grassBottom, top(1, px) * SCALE);
  const frameH = Math.ceil((grassBottom - grassTop) / 8) * 8;
  const variants = picks(Math.ceil((grassBottom - grassY) / CELL), cols, 8, rand);
  const blade = ['#28781f', '#57931d', '#57931d'].map(hex), edge = hex('#1f6b28');
  const sheet = new Uint8Array(OW * frameH * 8 * 4);
  for (let f = 0; f < 8; f++) {
    const base = f * frameH;
    const at = (X, Y) => ((base + Y - grassTop) * OW + X) * 4;
    for (let X = 0; X < OW; X++) {
      const px = Math.floor(X / SCALE);
      for (let Y = grassY; Y < top(1, px) * SCALE; Y++) {
        const ty = Y - grassY, v = variants[Math.floor(ty / CELL)][Math.floor(X / CELL)];
        const tx = Math.floor((X % CELL) / UNIT), tyIn = Math.floor((ty % CELL) / UNIT);
        const ai = ((v * TILE + tyIn) * grassAtlas.width + f * TILE + tx) * 4;
        put(sheet, at(X, Y), grassAtlas.data, ai);
      }
      // the mockup's blades, one per pixel column (UNIT units wide): a dark edge pixel row on the grass's top and one
      // over it, then every column whose (x * 7 + 3) % 5 is under 3 grows a blade 2 to 4 pixels tall over the top
      for (let Y = grassY - UNIT; Y < grassY + UNIT; Y++) sheet.set(edge, at(X, Y));
      const q = Math.floor(X / UNIT), t = (q * 7 + 3) % 5;
      if (t < 3) for (let Y = grassY - (2 + t) * UNIT; Y < grassY; Y++) sheet.set(blade[t], at(X, Y));
    }
  }
  return {
    soil: { width: OW, height: OH, data: out },
    grass: { width: OW, height: frameH * 8, data: sheet },
    frameH, grassTop, wormPixels: worm.length,
  };
}

module.exports = { tiles, UNIT, CELL };
