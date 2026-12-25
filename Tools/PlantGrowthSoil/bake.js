'use strict';
// bakes the ground of the plant growth screen into two pngs for unity
// it runs the cowork mockup's own drawing code, its soil part taken from the page on each run, on a small pixel canvas
// that does exactly what that code asks for, then saves what the soil and grass canvases hold
// the readme next to this file says what it reads and writes and how to run it

const fs = require('fs');
const os = require('os');
const path = require('path');
const vm = require('vm');
const zlib = require('zlib');
const crypto = require('crypto');
const { execFileSync } = require('child_process');
const { pathToFileURL } = require('url');
const { tiles, CELL } = require('./tiles');

const PROJECT = path.resolve(__dirname, '..', '..');
const DEFAULT_PAGE = path.resolve(PROJECT, '..', "Tommy's Life", '80 Artifacts', 'data', 'Plant Growth roots mockup (28eb4e16) index.html');
const DEFAULT_OUT = path.join(PROJECT, 'Assets', 'Resources', 'PlantGrowth');
const DEFAULT_EDGE = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const FRAMES = 8;
// the soil code is the part of the page script between these two
const SECTION_START = '// --- soil ---';
const SECTION_END = 'function startGrass';

// png reading and writing, 8 bit only, no interlace

const PNG_SIGNATURE = Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]);
const CRC_TABLE = (() => {
  const t = new Uint32Array(256);
  for (let n = 0; n < 256; n++) {
    let c = n;
    for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
    t[n] = c >>> 0;
  }
  return t;
})();

function crc32(buf) {
  let c = 0xffffffff;
  for (let i = 0; i < buf.length; i++) c = CRC_TABLE[(c ^ buf[i]) & 255] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}

function paeth(a, b, c) {
  const p = a + b - c, pa = Math.abs(p - a), pb = Math.abs(p - b), pc = Math.abs(p - c);
  return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
}

// returns the width, the height and the pixels as rgba bytes, top row first
function decodePng(buf) {
  if (buf.length < 8 || !buf.subarray(0, 8).equals(PNG_SIGNATURE)) throw new Error('not a png');
  let o = 8, width = 0, height = 0, depth = 0, colourType = 0, interlace = 0, palette = null, transparency = null;
  const idat = [];
  while (o + 8 <= buf.length) {
    const len = buf.readUInt32BE(o), type = buf.toString('latin1', o + 4, o + 8), data = buf.subarray(o + 8, o + 8 + len);
    if (type === 'IHDR') {
      width = data.readUInt32BE(0); height = data.readUInt32BE(4);
      depth = data[8]; colourType = data[9]; interlace = data[12];
    } else if (type === 'PLTE') palette = data;
    else if (type === 'tRNS') transparency = data;
    else if (type === 'IDAT') idat.push(data);
    else if (type === 'IEND') break;
    o += 12 + len;
  }
  if (depth !== 8) throw new Error('only 8 bit pngs are read, this one has ' + depth + ' bits');
  if (interlace) throw new Error('interlaced pngs are not read');
  const channels = { 0: 1, 2: 3, 3: 1, 4: 2, 6: 4 }[colourType];
  if (!channels) throw new Error('unknown png colour type ' + colourType);
  const raw = zlib.inflateSync(Buffer.concat(idat)), stride = width * channels;
  if (raw.length < height * (stride + 1)) throw new Error('png data is too short');
  const px = Buffer.alloc(height * stride);
  let prev = Buffer.alloc(stride);
  for (let y = 0; y < height; y++) {
    const filter = raw[y * (stride + 1)], src = raw.subarray(y * (stride + 1) + 1, (y + 1) * (stride + 1));
    const cur = px.subarray(y * stride, (y + 1) * stride);
    for (let i = 0; i < stride; i++) {
      const a = i >= channels ? cur[i - channels] : 0, b = prev[i], c = i >= channels ? prev[i - channels] : 0;
      let v = src[i];
      if (filter === 1) v += a;
      else if (filter === 2) v += b;
      else if (filter === 3) v += (a + b) >> 1;
      else if (filter === 4) v += paeth(a, b, c);
      else if (filter !== 0) throw new Error('unknown png filter ' + filter);
      cur[i] = v & 255;
    }
    prev = cur;
  }
  const data = new Uint8Array(width * height * 4);
  for (let i = 0; i < width * height; i++) {
    let r, g, b, a = 255;
    if (colourType === 6) { r = px[i * 4]; g = px[i * 4 + 1]; b = px[i * 4 + 2]; a = px[i * 4 + 3]; }
    else if (colourType === 2) {
      r = px[i * 3]; g = px[i * 3 + 1]; b = px[i * 3 + 2];
      if (transparency && r === transparency.readUInt16BE(0) && g === transparency.readUInt16BE(2) && b === transparency.readUInt16BE(4)) a = 0;
    } else if (colourType === 0) { r = g = b = px[i]; if (transparency && r === transparency.readUInt16BE(0)) a = 0; }
    else if (colourType === 4) { r = g = b = px[i * 2]; a = px[i * 2 + 1]; }
    else {
      const k = px[i];
      if (!palette || k * 3 + 2 >= palette.length) throw new Error('png palette index out of range');
      r = palette[k * 3]; g = palette[k * 3 + 1]; b = palette[k * 3 + 2];
      a = transparency && k < transparency.length ? transparency[k] : 255;
    }
    data[i * 4] = r; data[i * 4 + 1] = g; data[i * 4 + 2] = b; data[i * 4 + 3] = a;
  }
  return { width, height, data };
}

function pngChunk(type, data) {
  const head = Buffer.alloc(4);
  head.writeUInt32BE(data.length);
  const body = Buffer.concat([Buffer.from(type, 'latin1'), data]);
  const crc = Buffer.alloc(4);
  crc.writeUInt32BE(crc32(body));
  return Buffer.concat([head, body, crc]);
}

// filters one row into out and returns how busy the result is, the usual way to pick a filter per row
function filterRow(filter, cur, prev, bpp, out) {
  let sum = 0;
  for (let i = 0; i < cur.length; i++) {
    const a = i >= bpp ? cur[i - bpp] : 0, b = prev[i], c = i >= bpp ? prev[i - bpp] : 0;
    const p = filter === 1 ? a : filter === 2 ? b : filter === 3 ? (a + b) >> 1 : filter === 4 ? paeth(a, b, c) : 0;
    const v = (cur[i] - p) & 255;
    out[i] = v;
    sum += v < 128 ? v : 256 - v;
  }
  return sum;
}

// writes rgb when every pixel is opaque, rgba otherwise, with no colour chunks
function encodePng(width, height, rgba) {
  let opaque = true;
  for (let i = 3; i < rgba.length; i += 4) if (rgba[i] !== 255) { opaque = false; break; }
  const channels = opaque ? 3 : 4, stride = width * channels;
  const px = Buffer.alloc(height * stride);
  for (let i = 0, j = 0; i < width * height; i++) {
    px[j++] = rgba[i * 4]; px[j++] = rgba[i * 4 + 1]; px[j++] = rgba[i * 4 + 2];
    if (!opaque) px[j++] = rgba[i * 4 + 3];
  }
  const raw = Buffer.alloc(height * (stride + 1)), trial = Buffer.alloc(stride);
  let prev = Buffer.alloc(stride);
  for (let y = 0; y < height; y++) {
    const cur = px.subarray(y * stride, (y + 1) * stride);
    let best = 0, bestSum = Infinity;
    for (let f = 0; f < 5; f++) {
      const sum = filterRow(f, cur, prev, channels, trial);
      if (sum < bestSum) { bestSum = sum; best = f; }
    }
    raw[y * (stride + 1)] = best;
    filterRow(best, cur, prev, channels, raw.subarray(y * (stride + 1) + 1, (y + 1) * (stride + 1)));
    prev = cur;
  }
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(width, 0); ihdr.writeUInt32BE(height, 4);
  ihdr[8] = 8; ihdr[9] = opaque ? 2 : 6; ihdr[10] = 0; ihdr[11] = 0; ihdr[12] = 0;
  return Buffer.concat([PNG_SIGNATURE, pngChunk('IHDR', ihdr), pngChunk('IDAT', zlib.deflateSync(raw, { level: 9 })), pngChunk('IEND', Buffer.alloc(0))]);
}

function dataUrlBytes(url) {
  const m = /^data:image\/png;base64,([\s\S]*)$/.exec(String(url));
  if (!m) throw new Error('only png data urls can be loaded: ' + String(url).slice(0, 40));
  return Buffer.from(m[1], 'base64');
}

// a tiny canvas that knows only what the soil code uses
// it throws on anything it could not draw exactly the way a browser does, so a change in the mockup
// that needs more shows up as an error here instead of as wrong pixels

function strict(api, what) {
  return new Proxy(api, {
    get(t, k) {
      if (typeof k === 'string' && !(k in t)) throw new Error('the bake ' + what + ' has no ' + k);
      return t[k];
    },
    set(t, k, v) {
      if (typeof k === 'string' && !(k in t)) throw new Error('the bake ' + what + ' cannot set ' + k);
      t[k] = v;
      return true;
    },
  });
}

function parseColour(v) {
  const s = String(v).trim().toLowerCase();
  let m = /^#([0-9a-f]{3})$/.exec(s);
  if (m) return [...m[1]].map(h => parseInt(h + h, 16)).concat(255);
  m = /^#([0-9a-f]{6})$/.exec(s);
  if (m) return [0, 2, 4].map(i => parseInt(m[1].slice(i, i + 2), 16)).concat(255);
  throw new Error('the bake canvas takes only opaque hex colours, not ' + v);
}

class BakePath {
  constructor() { this.subpaths = []; this.current = null; }
  moveTo(x, y) { this.current = [[+x, +y]]; this.subpaths.push(this.current); }
  lineTo(x, y) { if (!this.current) this.moveTo(x, y); else this.current.push([+x, +y]); }
  closePath() {
    if (!this.current) return;
    const first = this.current[0];
    this.current = [[first[0], first[1]]];
    this.subpaths.push(this.current);
  }
}

// which pixels a path covers, sampled at pixel centres with the given fill rule
// on whole pixel corners and with only level and upright edges this is exactly the browser's clip,
// its edge smoothing then covers each pixel fully or not at all
function rasterise(p, width, height, rule) {
  const edges = [];
  for (const sp of p.subpaths) {
    if (sp.length < 2) continue;
    for (let i = 0; i < sp.length; i++) {
      const [x0, y0] = sp[i], [x1, y1] = sp[(i + 1) % sp.length];
      if (![x0, y0, x1, y1].every(Number.isInteger)) throw new Error('the bake clips only paths whose corners are on whole pixels');
      if (x0 !== x1 && y0 !== y1) throw new Error('the bake clips only paths made of level and upright lines');
      if (y0 !== y1) edges.push({ x: x0, top: Math.min(y0, y1), bottom: Math.max(y0, y1), dir: y1 > y0 ? 1 : -1 });
    }
  }
  const mask = new Uint8Array(width * height);
  for (let y = 0; y < height; y++) {
    const yc = y + 0.5;
    const cross = edges.filter(e => e.top <= yc && yc < e.bottom).sort((a, b) => a.x - b.x);
    let wind = 0, k = 0;
    for (let x = 0; x < width; x++) {
      const xc = x + 0.5;
      while (k < cross.length && cross[k].x < xc) { wind += cross[k].dir; k++; }
      if (rule === 'evenodd' ? wind & 1 : wind !== 0) mask[y * width + x] = 1;
    }
  }
  return mask;
}

class BakeImage {
  constructor() {
    this.onload = null; this.onerror = null; this.error = null;
    this.width = this.height = this.naturalWidth = this.naturalHeight = 0;
    this.pixels = null; this.complete = false; this._src = '';
    BakeImage.all.push(this);
  }
  get src() { return this._src; }
  set src(url) {
    this._src = url;
    setImmediate(() => {
      try {
        const png = decodePng(dataUrlBytes(url));
        this.width = this.naturalWidth = png.width;
        this.height = this.naturalHeight = png.height;
        this.pixels = png.data;
        this.complete = true;
      } catch (e) {
        this.error = e;
        if (this.onerror) this.onerror(e);
        return;
      }
      if (this.onload) this.onload();
    });
  }
}
BakeImage.all = [];

function canvasSize(v) {
  const n = Number(v);
  if (!Number.isInteger(n) || n < 0) throw new Error('the bake canvas size must be a whole number, not ' + v);
  return n;
}

class BakeCanvas {
  constructor(id) {
    this.id = id; this.style = {}; this._w = 300; this._h = 150; this._ctx = null;
    this.data = new Uint8Array(this._w * this._h * 4);
    this.partial = 0;
  }
  get width() { return this._w; }
  set width(v) { this._w = canvasSize(v); this._reset(); }
  get height() { return this._h; }
  set height(v) { this._h = canvasSize(v); this._reset(); }
  // setting either size clears the canvas and its drawing state, as in a browser
  _reset() {
    this.data = new Uint8Array(this._w * this._h * 4);
    if (this._ctx) this._ctx.reset();
  }
  getContext(kind) {
    if (kind !== '2d') throw new Error('the bake canvas has only a 2d context');
    if (!this._ctx) this._ctx = makeContext(this);
    return this._ctx.api;
  }
}

function makeContext(canvas) {
  let state, stack;
  const reset = () => { state = { colour: [0, 0, 0, 255], style: '#000000', clip: null }; stack = []; };
  reset();
  const wholeRect = (x, y, w, h, what) => {
    if (![x, y, w, h].every(Number.isFinite)) return null;
    if (w < 0) { x += w; w = -w; }
    if (h < 0) { y += h; h = -h; }
    if (![x, y, w, h].every(Number.isInteger)) throw new Error('the bake canvas ' + what + ' takes only whole pixels, not ' + [x, y, w, h].join(' '));
    const x0 = Math.max(0, x), y0 = Math.max(0, y), x1 = Math.min(canvas.width, x + w), y1 = Math.min(canvas.height, y + h);
    return x0 < x1 && y0 < y1 ? [x0, y0, x1, y1] : null;
  };
  const fill = (rect, rgba) => {
    if (!rect) return;
    const [x0, y0, x1, y1] = rect, W = canvas.width, d = canvas.data, clip = state.clip;
    for (let y = y0; y < y1; y++) for (let x = x0; x < x1; x++) {
      const i = y * W + x;
      if (clip && !clip[i]) continue;
      d[i * 4] = rgba[0]; d[i * 4 + 1] = rgba[1]; d[i * 4 + 2] = rgba[2]; d[i * 4 + 3] = rgba[3];
    }
  };
  const api = {
    get canvas() { return canvas; },
    get fillStyle() { return state.style; },
    set fillStyle(v) { state.colour = parseColour(v); state.style = String(v); },
    save() { stack.push({ colour: state.colour, style: state.style, clip: state.clip }); },
    restore() { if (stack.length) state = stack.pop(); },
    fillRect(x, y, w, h) { fill(wholeRect(+x, +y, +w, +h, 'fillRect'), state.colour); },
    clearRect(x, y, w, h) { fill(wholeRect(+x, +y, +w, +h, 'clearRect'), [0, 0, 0, 0]); },
    clip(p, rule) {
      if (!(p instanceof BakePath)) throw new Error('the bake canvas clips only with a Path2D');
      rule = rule === undefined ? 'nonzero' : rule;
      if (rule !== 'nonzero' && rule !== 'evenodd') throw new Error('unknown fill rule ' + rule);
      const mask = rasterise(p, canvas.width, canvas.height, rule);
      if (state.clip) for (let i = 0; i < mask.length; i++) mask[i] &= state.clip[i];
      state.clip = mask;
    },
    drawImage(img, ...a) {
      if (!(img instanceof BakeImage)) throw new Error('the bake canvas draws only loaded images');
      if (!img.complete) throw new Error('an image was drawn before it loaded' + (img.error ? ': ' + img.error.message : ''));
      if (a.length !== 8) throw new Error('the bake canvas takes only drawImage with a source and a destination rectangle');
      let [sx, sy, sw, sh, dx, dy, dw, dh] = a.map(Number);
      if (![sx, sy, sw, sh, dx, dy, dw, dh].every(Number.isFinite)) return;
      if (sw < 0) { sx += sw; sw = -sw; }
      if (sh < 0) { sy += sh; sh = -sh; }
      if (dw < 0) { dx += dw; dw = -dw; }
      if (dh < 0) { dy += dh; dh = -dh; }
      if (sw !== dw || sh !== dh) throw new Error('the bake canvas draws images only at their own size');
      if (![sx, sy, sw, sh, dx, dy].every(Number.isInteger)) throw new Error('the bake canvas draws images only on whole pixels');
      // a source rectangle past the image is cut back to it, and the destination with it
      const cx0 = Math.max(sx, 0), cy0 = Math.max(sy, 0), cx1 = Math.min(sx + sw, img.width), cy1 = Math.min(sy + sh, img.height);
      if (cx0 >= cx1 || cy0 >= cy1) return;
      const W = canvas.width, H = canvas.height, d = canvas.data, s = img.pixels, clip = state.clip;
      for (let v = cy0; v < cy1; v++) {
        const y = dy + v - sy;
        if (y < 0 || y >= H) continue;
        for (let u = cx0; u < cx1; u++) {
          const x = dx + u - sx;
          if (x < 0 || x >= W) continue;
          const i = y * W + x;
          if (clip && !clip[i]) continue;
          const j = (v * img.width + u) * 4, sa = s[j + 3];
          if (sa === 0) continue;
          if (sa === 255) { d[i * 4] = s[j]; d[i * 4 + 1] = s[j + 1]; d[i * 4 + 2] = s[j + 2]; d[i * 4 + 3] = 255; continue; }
          // see through pixels: source over in plain numbers, a browser may round these a little differently
          canvas.partial++;
          const da = d[i * 4 + 3] / 255, a1 = sa / 255, oa = a1 + da * (1 - a1);
          for (let c = 0; c < 3; c++) d[i * 4 + c] = Math.round((s[j + c] * a1 + d[i * 4 + c] * da * (1 - a1)) / oa);
          d[i * 4 + 3] = Math.round(oa * 255);
        }
      }
    },
  };
  return { reset, api: strict(api, 'canvas context') };
}

// reading the mockup page

function scripts(html) {
  const out = [], re = /<script\b([^>]*)>([\s\S]*?)<\/script>/g;
  let m;
  while ((m = re.exec(html))) {
    const bodyStart = m.index + m[0].indexOf('>') + 1;
    out.push({ attrs: m[1], body: m[2], bodyStart, bodyEnd: bodyStart + m[2].length });
  }
  return out;
}

function readPage(file) {
  const html = fs.readFileSync(file, 'utf8');
  const all = scripts(html);
  const ground = all.find(s => /\bid\s*=\s*["']?ground\b/.test(s.attrs));
  if (!ground) throw new Error('the page has no ground script with the grass and dirt textures');
  const main = all.find(s => s.body.includes('function drawSoil') && s.body.includes('function drawGrass'));
  if (!main) throw new Error('the page has no script with drawSoil and drawGrass');
  const a = main.body.indexOf(SECTION_START), b = main.body.indexOf(SECTION_END, a);
  if (a < 0 || b < 0) throw new Error('the soil part of the page script was not found between "' + SECTION_START + '" and "' + SECTION_END + '"');
  return { html, groundJson: ground.body, section: main.body.slice(a, b), main };
}

// running the soil code

async function bake(pageFile) {
  const page = readPage(pageFile);
  const el = {
    ground: { textContent: page.groundJson },
    soil: new BakeCanvas('soil'),
    grass: new BakeCanvas('grass'),
    roots: new BakeCanvas('roots'),
    stage: { style: {} },
    tags: { innerHTML: '' },
  };
  const document = strict({
    getElementById(id) {
      if (!(id in el)) throw new Error('the bake page has no element ' + id);
      return el[id];
    },
  }, 'document');
  let handed = null;
  BakeImage.all = [];
  const context = vm.createContext({
    document, Image: BakeImage, Path2D: BakePath, console,
    __bake: { hand(o) { handed = o; } },
  });
  // the page wraps its script in a block, so the soil part runs in one too
  const code = '{\n' + page.section + '\n;__bake.hand({ W, H, SKY, LH, drawSoil, drawGrass, texReady, setFrame: f => { grassF = f; }, edges: () => bnd });\n}\n';
  vm.runInContext(code, context, { filename: 'mockup soil code' });
  await handed.texReady;
  for (const im of BakeImage.all) if (!im.complete) throw new Error('a mockup texture did not load: ' + (im.error ? im.error.message : 'no data'));

  handed.drawSoil();
  const { W, H, SKY, LH } = handed;
  if (el.soil.width !== W || el.soil.height !== H) throw new Error('the soil canvas is ' + el.soil.width + ' x ' + el.soil.height + ', not ' + W + ' x ' + H);
  const soil = { width: W, height: H, data: el.soil.data.slice() };

  // the grass code clears and draws only the top rows of its canvas, the sky and one layer and 8 more, so each frame is that band
  const frameH = SKY + LH + 8;
  const g = el.grass;
  if (g.width !== W || g.height < frameH) throw new Error('the grass canvas is ' + g.width + ' x ' + g.height);
  const sheet = new Uint8Array(W * frameH * FRAMES * 4);
  const frames = [];
  for (let f = 0; f < FRAMES; f++) {
    handed.setFrame(f);
    handed.drawGrass();
    for (let i = W * frameH * 4; i < g.data.length; i++) if (g.data[i]) throw new Error('drawGrass drew below row ' + frameH + ', the frame height has to grow');
    sheet.set(g.data.subarray(0, W * frameH * 4), f * W * frameH * 4);
    frames.push(g.data.slice());
  }
  const grass = { width: W, height: frameH * FRAMES, data: sheet };
  // the wavy layer edges drawSoil made (bnd[k][px], art rows from each layer's flat top), for the 64 px tiles step
  const bnd = handed.edges().map(row => row.slice());
  return { page, soil, grass, frames, frameH, W, H, SKY, LH, bnd, partial: el.soil.partial + g.partial };
}

// unity import settings for a new texture: default type, point, clamp, no mipmaps, no compression, size kept

function textureMeta(guid) {
  const platform = target => `  - serializedVersion: 4
    buildTarget: ${target}
    maxTextureSize: 4096
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
`;
  return `fileFormatVersion: 2
guid: ${guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 4096
  textureSettings:
    serializedVersion: 2
    filterMode: 0
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {x: 0.5, y: 0.5}
  spritePixelsToUnits: 100
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
${platform('DefaultTexturePlatform')}${platform('Standalone')}  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData:
    physicsShape: []
    bones: []
    spriteID:
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
`;
}

function samePixels(file, img) {
  if (!fs.existsSync(file)) return false;
  try {
    const old = decodePng(fs.readFileSync(file));
    return old.width === img.width && old.height === img.height && Buffer.from(old.data).equals(Buffer.from(img.data));
  } catch (e) { return false; }
}

// the meta goes first so unity imports the png with these settings, and an existing meta is kept with its guid
function writeTexture(dir, name, img) {
  fs.mkdirSync(dir, { recursive: true });
  const file = path.join(dir, name + '.png'), meta = file + '.meta';
  let guid = null;
  if (!fs.existsSync(meta)) {
    guid = crypto.randomBytes(16).toString('hex');
    fs.writeFileSync(meta, textureMeta(guid));
  } else {
    const m = /^guid:\s*([0-9a-f]{32})/m.exec(fs.readFileSync(meta, 'utf8'));
    guid = m ? m[1] : '?';
  }
  if (samePixels(file, img)) return { file, guid, written: false };
  fs.writeFileSync(file, encodePng(img.width, img.height, img.data));
  return { file, guid, written: true };
}

// checking against a real browser: a copy of the page renders in headless edge and hands back its canvases

function capturePage(page) {
  const { html, main } = page;
  const close = html.lastIndexOf('}', main.bodyEnd);
  if (close < main.bodyStart) throw new Error('the page script does not end with its block');
  const capture = `
;(function(){let tries=0;const go=()=>{
 if(!(Array.isArray(bnd)&&bnd.length)&&tries++<400){setTimeout(go,50);return}
 const out={errors:window.__bakeErrors||[],soil:null,grass:[]};
 try{clearInterval(grassT);out.soil=document.getElementById('soil').toDataURL('image/png');
  for(let f=0;f<${FRAMES};f++){grassF=f;drawGrass();out.grass.push(document.getElementById('grass').toDataURL('image/png'))}}
 catch(e){out.errors.push(String(e&&e.stack||e))}
 const pre=document.createElement('pre');pre.id='bakeout';pre.textContent=JSON.stringify(out);document.body.appendChild(pre)};
 texReady.then(()=>setTimeout(go,0))})();
`;
  const errors = '<script>window.__bakeErrors=[];addEventListener("error",e=>__bakeErrors.push(String(e.message)));' +
    'addEventListener("unhandledrejection",e=>__bakeErrors.push(String(e.reason&&e.reason.stack||e.reason)));</script>';
  let out = html.slice(0, main.bodyStart) + html.slice(main.bodyStart, close) + capture + html.slice(close);
  // the web font link is left out so the render needs no network, the canvases draw no text
  out = out.replace(/<link\b[^>]*fonts\.(googleapis|gstatic)\.com[^>]*>/g, '');
  const head = out.indexOf('<head>');
  return head >= 0 ? out.slice(0, head + 6) + errors + out.slice(head + 6) : errors + out;
}

function countDiff(a, b, width, rows, startRow) {
  let n = 0, worst = 0;
  for (let y = startRow; y < startRow + rows; y++) for (let x = 0; x < width; x++) {
    const i = (y * width + x) * 4;
    let d = 0;
    for (let c = 0; c < 4; c++) d = Math.max(d, Math.abs(a[i + c] - b[i + c]));
    if (d) { n++; worst = Math.max(worst, d); }
  }
  return { n, worst };
}

function verify(result, edge) {
  if (!fs.existsSync(edge)) throw new Error('edge was not found at ' + edge + ', give its path with --edge');
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'plantgrowthbake'));
  try {
    const copy = path.join(dir, 'page.html');
    fs.writeFileSync(copy, capturePage(result.page));
    const dom = execFileSync(edge, ['--headless=new', '--disable-gpu', '--no-first-run', '--no-default-browser-check',
      '--user-data-dir=' + path.join(dir, 'profile'), '--virtual-time-budget=15000', '--dump-dom', pathToFileURL(copy).href],
      { encoding: 'utf8', maxBuffer: 256 << 20, timeout: 180000, stdio: ['ignore', 'pipe', 'ignore'] });
    const m = /<pre id="bakeout">([\s\S]*?)<\/pre>/.exec(dom);
    if (!m) throw new Error('edge gave back no canvases (' + dom.length + ' characters of page)');
    const got = JSON.parse(m[1].replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&amp;/g, '&'));
    if (got.errors.length) console.log('page errors in edge:\n  ' + got.errors.join('\n  '));
    if (!got.soil || got.grass.length !== FRAMES) throw new Error('edge gave back ' + (got.soil ? 1 : 0) + ' soil and ' + got.grass.length + ' grass canvases');
    const { W, H, frameH } = result;
    const soil = decodePng(dataUrlBytes(got.soil));
    if (soil.width !== W || soil.height !== H) throw new Error('edge soil canvas is ' + soil.width + ' x ' + soil.height);
    const report = { soil: countDiff(result.soil.data, soil.data, W, H, 0), grass: [], below: 0 };
    for (let f = 0; f < FRAMES; f++) {
      const fr = decodePng(dataUrlBytes(got.grass[f]));
      if (fr.width !== W || fr.height !== H) throw new Error('edge grass canvas is ' + fr.width + ' x ' + fr.height);
      report.grass.push(countDiff(result.frames[f], fr.data, W, frameH, 0));
      report.below += countDiff(result.frames[f], fr.data, W, H - frameH, frameH).n;
    }
    return report;
  } finally {
    // edge can hold its profile files for a moment after it quits, a leftover temp folder is no reason to fail
    try { fs.rmSync(dir, { recursive: true, force: true, maxRetries: 10, retryDelay: 200 }); } catch (e) { console.log('could not remove ' + dir); }
  }
}

async function run() {
  const args = process.argv.slice(2), opt = { page: DEFAULT_PAGE, out: DEFAULT_OUT, edge: DEFAULT_EDGE, verify: false, mockupSize: false };
  for (let i = 0; i < args.length; i++) {
    const a = args[i];
    if (a === '--page') opt.page = args[++i];
    else if (a === '--out') opt.out = args[++i];
    else if (a === '--edge') opt.edge = args[++i];
    else if (a === '--verify') opt.verify = true;
    else if (a === '--mockup-size') opt.mockupSize = true;
    else throw new Error('unknown argument ' + a + ' (use --page, --out, --verify, --edge, --mockup-size)');
  }
  const r = await bake(path.resolve(opt.page));
  if (r.partial) console.log('warning: ' + r.partial + ' see through texture pixels were blended, a browser may round them differently');
  // with a check the pngs are only written when edge agrees on every pixel
  if (opt.verify) {
    const v = verify(r, opt.edge);
    const worst = Math.max(v.soil.worst, ...v.grass.map(g => g.worst));
    console.log('edge check, pixels that differ: soil ' + v.soil.n + ' of ' + r.W * r.H + ', grass frames ' + v.grass.map(g => g.n).join(' ') +
      ' of ' + r.W * r.frameH + ' each, grass canvas below the frames ' + v.below + (worst ? ', largest channel difference ' + worst : ''));
    if (v.soil.n + v.grass.reduce((s, g) => s + g.n, 0) + v.below) {
      console.log('nothing written');
      process.exitCode = 1;
      return;
    }
  }
  // the game's pngs have the tiles at the plant's size, 128 units a tile (tiles.js); --mockup-size writes the page's own pixels instead
  const t = opt.mockupSize ? null : tiles(r, decodePng);
  const soil = t ? t.soil : r.soil, grass = t ? t.grass : r.grass, frameH = t ? t.frameH : r.frameH;
  for (const [name, img] of [['Soil', soil], ['Grass', grass]]) {
    const w = writeTexture(path.resolve(opt.out), name, img);
    console.log((w.written ? 'wrote ' : 'unchanged ') + w.file + '  ' + img.width + ' x ' + img.height + '  guid ' + w.guid);
  }
  console.log('grass frames: ' + FRAMES + ' of ' + frameH + ' rows, frame f at rows f*' + frameH + ' to f*' + frameH + '+' + (frameH - 1) +
    (t ? ', its top row at world row ' + t.grassTop + '; tiles ' + CELL + ' units across; worm pixels kept ' + t.wormPixels : ''));
}

if (require.main === module) run().catch(e => { console.error(e.stack || String(e)); process.exit(1); });

module.exports = { bake, decodePng, encodePng, verify, capturePage };
