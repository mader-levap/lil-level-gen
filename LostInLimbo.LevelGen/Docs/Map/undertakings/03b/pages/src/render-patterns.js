// Renders the greyscale, seamless patterns of the editor's advanced placeholder realizer (UNDERTAKING_03b.md, "Patterns"),
// and ../../img/patterns.png: each pattern repeated 2 x 2 and tinted, above a strip of the plain tint.
// Usage, from the repository root: node LostInLimbo.LevelGen/Docs/Map/undertakings/03b/pages/src/render-patterns.js
// Optional argument: output folder of the patterns (default: the sibling editor repository).
// Nothing here is random: the same script always gives the same pictures.
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const SIZE = 512;        // pixels per side, a power of two
const SAMPLES = 4;       // samples per pixel and axis, against jagged edges
const MIN_BRIGHTNESS = 0.8; // average brightness (linear) a pattern must keep, or its finish gets too dark

const root = path.resolve(__dirname, '../../../../../../..');
const out = path.resolve(process.argv[2] ||
  path.join(root, '../lil-level-editor/LostInLimbo.LevelEditor.Game/Resources/Game/AdvPlaceholder/Geometry'));

// --- Colour: patterns are given as stored (sRGB) greys 0..255, but averaged as light (linear).
const toLinear = v => { v /= 255; return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4; };
const toStored = v => 255 * (v <= 0.0031308 ? v * 12.92 : 1.055 * v ** (1 / 2.4) - 0.055);

// --- Helpers. All coordinates are in repeats: 0..1 is one texture, u to the right, v down.
const mod = (a, n) => ((a % n) + n) % n;
const mix = (a, b, t) => a + (b - a) * t;
const smooth = t => t * t * (3 - 2 * t);
const clamp = (v, a, b) => Math.min(b, Math.max(a, v));
// Fixed pseudo-random value 0..1 of two whole numbers.
const hash = (x, y, seed) => {
  let h = Math.imul(x, 374761393) ^ Math.imul(y, 668265263) ^ Math.imul(seed, 1274126177);
  h = Math.imul(h ^ (h >>> 13), 1274126177);
  return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
};
// Smooth noise 0..1 that repeats with the texture; nu and nv are its cells per repeat.
const noise = (u, v, nu, nv, seed) => {
  const x = u * nu, y = v * nv, x0 = Math.floor(x), y0 = Math.floor(y), fx = smooth(x - x0), fy = smooth(y - y0);
  const at = (i, j) => hash(mod(x0 + i, nu), mod(y0 + j, nv), seed);
  return mix(mix(at(0, 0), at(1, 0), fx), mix(at(0, 1), at(1, 1), fx), fy);
};
// Bricks, planks, blocks: which one a spot is in, and how far it is from its edge (in repeats).
const course = (u, v, columns, rows, shiftOf) => {
  const row = Math.floor(v * rows), x = u * columns - shiftOf(row), column = Math.floor(x);
  const inU = x - column, inV = v * rows - row;
  return { row: mod(row, rows), column: mod(column, columns), edge: Math.min(Math.min(inU, 1 - inU) / columns, Math.min(inV, 1 - inV) / rows) };
};

// --- Patterns. metres = size of one repeat, only for turning widths in metres into repeats.
const patterns = [
  { name: 'Wallpaper', metres: 1, tint: [205, 190, 150], grey: u => {
    const stripe = mod(u * 8, 2), line = Math.min(mod(u * 8, 1), 1 - mod(u * 8, 1)) / 8;
    if (line < 0.004) return 205;
    return stripe < 1 ? 250 : 233;
  } },
  { name: 'Ceiling', metres: 2, tint: [235, 235, 230], grey: (u, v) =>
    244 + 14 * (noise(u, v, 128, 128, 1) - 0.5) + 14 * (noise(u, v, 256, 256, 2) - 0.5) + 6 * (noise(u, v, 8, 8, 3) - 0.5) },
  { name: 'FloorWood', metres: 2, tint: [150, 105, 65], grey: (u, v) => {
    // Joints of neighbouring rows lie at least a fifth of a plank apart and form no stairs.
    const shifts = [0, 0.42, 0.17, 0.66, 0.33, 0.81, 0.5, 0.08, 0.74, 0.25, 0.92, 0.58, 0.13, 0.7, 0.38, 0.62];
    const plank = course(u, v, 2, 16, row => shifts[mod(row, 16)]);
    if (plank.edge * 2 < 0.004) return 130;
    const id = plank.row * 2 + plank.column;
    return 241 + 22 * (hash(id, 0, 4) - 0.5) + 16 * (noise(u, v, 6, 128, 5 + id % 3) - 0.5) + 8 * (noise(u, v, 24, 256, 9) - 0.5);
  } },
  { name: 'Roof', metres: 1, tint: [140, 60, 45], grey: (u, v) => {
    // Rows of 0.25 m, each tile hanging over the row below with a rounded end.
    const rows = 4, columns = 4, tip = 0.35;
    const tileAt = row => {
      const x = u * columns - (mod(row, 2) ? 0.5 : 0), column = Math.floor(x), across = 2 * (x - column) - 1;
      return { row: mod(row, rows), column: mod(column, columns), across, end: row + 1 + tip * Math.sqrt(1 - across * across) - tip * 0.5 };
    };
    const y = v * rows;
    let row = Math.floor(y) - 1;
    while (tileAt(row).end < y) row++; // the uppermost tile that still reaches down to here
    const tile = tileAt(row), left = tile.end - y;
    const shadow = 1 - clamp((y - tileAt(row - 1).end) / 0.22, 0, 1); // cast by the row above
    if (left < 0.045) return 175;
    if (1 - Math.abs(tile.across) < 0.045) return 185;
    return 250 - 14 * hash(tile.row * columns + tile.column, 0, 11) - 45 * shadow;
  } },
  { name: 'Facade', metres: 1, tint: [170, 160, 145], grey: (u, v) => {
    const brick = course(u, v, 4, 12, row => mod(row, 2) * 0.5);
    if (brick.edge < 0.005) return 188;
    return 244 + 18 * (hash(brick.row * 4 + brick.column, 0, 12) - 0.5) + 12 * (noise(u, v, 64, 64, 13) - 0.5);
  } },
  { name: 'Fundament', metres: 2, tint: [63, 143, 127], grey: (u, v) => {
    const block = course(u, v, 2, 4, row => mod(row, 2) * 0.5);
    if (block.edge * 2 < 0.01) return 165;
    const pit = noise(u, v, 96, 96, 14) > 0.9 ? 22 : 0;
    return 243 + 12 * (hash(block.row * 2 + block.column, 0, 15) - 0.5) + 14 * (noise(u, v, 12, 12, 16) - 0.5) - pit;
  } },
  { name: 'Plain', metres: 1, tint: [128, 128, 128], grey: (u, v) => {
    const toLine = n => Math.min(...[u, v].map(t => Math.abs(t * n - Math.round(t * n)) / n));
    return toLine(1) < 0.004 ? 215 : toLine(4) < 0.002 ? 234 : 250;
  } },
];

// --- PNG, 8 bits per channel, RGB.
const crcTable = Array.from({ length: 256 }, (_, n) => { for (let k = 0; k < 8; k++) n = n & 1 ? (n >>> 1) ^ 0xedb88320 : n >>> 1; return n >>> 0; });
const chunk = (type, data) => {
  const body = Buffer.concat([Buffer.from(type, 'latin1'), data]), head = Buffer.alloc(4), tail = Buffer.alloc(4);
  let crc = 0xffffffff;
  for (const byte of body) crc = crcTable[(crc ^ byte) & 255] ^ (crc >>> 8);
  head.writeUInt32BE(data.length);
  tail.writeUInt32BE((crc ^ 0xffffffff) >>> 0);
  return Buffer.concat([head, body, tail]);
};
const writePng = (file, width, height, pixel) => {
  const raw = Buffer.alloc((width * 3 + 1) * height);
  for (let y = 0, i = 0; y < height; y++) {
    raw[i++] = 0;
    for (let x = 0; x < width; x++) for (const value of pixel(x, y)) raw[i++] = clamp(Math.round(value), 0, 255);
  }
  const header = Buffer.alloc(13);
  header.writeUInt32BE(width, 0);
  header.writeUInt32BE(height, 4);
  header.set([8, 2, 0, 0, 0], 8);
  fs.mkdirSync(path.dirname(file), { recursive: true });
  fs.writeFileSync(file, Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', header),
    chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]));
};

// --- Render.
for (const pattern of patterns) {
  pattern.light = new Float64Array(SIZE * SIZE);
  let sum = 0;
  for (let y = 0; y < SIZE; y++) for (let x = 0; x < SIZE; x++) {
    let light = 0;
    for (let j = 0; j < SAMPLES; j++) for (let i = 0; i < SAMPLES; i++)
      light += toLinear(clamp(pattern.grey((x + (i + 0.5) / SAMPLES) / SIZE, (y + (j + 0.5) / SAMPLES) / SIZE), 0, 255));
    sum += pattern.light[y * SIZE + x] = light / SAMPLES ** 2;
  }
  const brightness = sum / SIZE ** 2;
  console.log(`${pattern.name.padEnd(10)} ${pattern.metres} m, average brightness ${(100 * brightness).toFixed(1)} %`);
  if (brightness < MIN_BRIGHTNESS) throw new Error(`${pattern.name} is too dark.`);
  writePng(path.join(out, `${pattern.name}.png`), SIZE, SIZE, (x, y) => {
    const grey = toStored(pattern.light[y * SIZE + x]);
    return [grey, grey, grey];
  });
}

// Overview: four per row in the order above.
const PER_ROW = 4, REPEAT = SIZE / 2, STRIP = 32, GAP = 16, CELL = 2 * REPEAT;
const cellHeight = CELL + STRIP + GAP, cellWidth = CELL + GAP;
writePng(path.join(__dirname, '../../img/patterns.png'), PER_ROW * cellWidth - GAP, Math.ceil(patterns.length / PER_ROW) * cellHeight - GAP, (x, y) => {
  const pattern = patterns[Math.floor(y / cellHeight) * PER_ROW + Math.floor(x / cellWidth)], inX = x % cellWidth, inY = y % cellHeight;
  if (!pattern || inX >= CELL || inY >= CELL + STRIP) return [255, 255, 255];
  if (inY >= CELL) return pattern.tint;
  const px = (inX % REPEAT) * 2, py = (inY % REPEAT) * 2, at = (i, j) => pattern.light[(py + j) * SIZE + px + i];
  const light = (at(0, 0) + at(1, 0) + at(0, 1) + at(1, 1)) / 4;
  return pattern.tint.map(channel => toStored(toLinear(channel) * light));
});
