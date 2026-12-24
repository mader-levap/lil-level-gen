// Renders the greyscale, seamless patterns of the editor's advanced placeholder realizer (UNDERTAKING_03b.md, "Patterns"),
// and ../../img/patterns.png: one row per pattern, with its tinted colour, its maps and a lit preview.
// Each pattern X has X.png (grey, sRGB) and four maps of plain values: X_N.png (normals, green up), X_R.png (roughness),
// X_AO.png (ambient occlusion) and X_S.png (strength of reflection). Patterns with bare metal also have X_M.png (metalness).
// Usage, from the repository root: node LostInLimbo.LevelGen/Docs/Map/undertakings/03b/pages/src/render-patterns.js
// Optional argument: output folder of the patterns (default: the sibling editor repository).
// Nothing here is random: the same script always gives the same pictures.
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const SIZE = 512;        // pixels per side, a power of two
const SAMPLES = 4;       // samples per pixel and axis, against jagged edges
const MIN_BRIGHTNESS = 0.8; // average brightness (linear) a pattern must keep, or its finish gets too dark

const MAX_SLOPE = 1;     // steepest relief in normal maps (45 degrees): steeper spots would catch light on walls that face away from it
const AO_RADIUS = 0.05;  // how far away a rise still blocks light, metres
const AO_DIRECTIONS = 16;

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

// Joints of neighbouring rows of planks lie at least a fifth of a plank apart and form no stairs.
const PLANK_SHIFTS = [0, 0.42, 0.17, 0.66, 0.33, 0.81, 0.5, 0.08, 0.74, 0.25, 0.92, 0.58, 0.13, 0.7, 0.38, 0.62];
// Rises from 0 at a to 1 at b, without a kink at either end.
const ramp = (x, a, b) => smooth(clamp((x - a) / (b - a), 0, 1));

const plankAt = (u, v) => course(u, v, 2, 16, row => PLANK_SHIFTS[mod(row, 16)]);
const brickAt = (u, v) => course(u, v, 4, 12, row => mod(row, 2) * 0.5);
const blockAt = (u, v) => course(u, v, 2, 4, row => mod(row, 2) * 0.5);

// Roof: rows of 0.25 m, each tile hanging over the row below with a rounded end.
const TILE_ROWS = 4, TILE_COLUMNS = 4, TILE_TIP = 0.35;
const roofAt = (u, v) => {
  const tileAt = row => {
    const x = u * TILE_COLUMNS - (mod(row, 2) ? 0.5 : 0), column = Math.floor(x), across = 2 * (x - column) - 1;
    return { id: mod(row, TILE_ROWS) * TILE_COLUMNS + mod(column, TILE_COLUMNS), across, end: row + 1 + TILE_TIP * Math.sqrt(1 - across * across) - TILE_TIP * 0.5 };
  };
  const y = v * TILE_ROWS;
  let row = Math.floor(y) - 1;
  while (tileAt(row).end < y) row++; // the uppermost tile that still reaches down to here
  const tile = tileAt(row);
  // In rows: how far it is down to the tile's own end, and up to the end of the tile above. side = distance to its long edge, metres.
  return { id: tile.id, left: tile.end - y, below: y - tileAt(row - 1).end, side: (1 - Math.abs(tile.across)) / (2 * TILE_COLUMNS) };
};

// A value that is slow to work out, drawn once at the resolution of the samples, as every map asks for it.
const drawn = valueAt => {
  const side = SIZE * SAMPLES, values = new Float32Array(side * side);
  for (let j = 0; j < side; j++) for (let i = 0; i < side; i++) values[j * side + i] = valueAt((i + 0.5) / side, (j + 0.5) / side);
  return (u, v) => values[Math.floor(mod(v, 1) * side) * side + Math.floor(mod(u, 1) * side)];
};
// Marks scattered over a surface, in no direction: 0 beside them, 1 on them. Drawn once at the resolution of the samples, as
// every map asks for them. Each lies in a cell of its own, so they spread evenly. count = marks per side and repeat;
// markAt(value) gives a mark's length and radius in metres and how uneven its edge is; value(n) = fixed random numbers of it.
const marks = (metres, layers) => {
  const side = SIZE * SAMPLES, values = new Float32Array(side * side), pixel = metres / side, soft = 0.0015;
  layers.forEach(({ count, markAt }, layer) => {
    for (let n = 0; n < count * count; n++) {
      const value = part => hash(n % count + 17 * part, Math.floor(n / count) + 31 * part, 20 + layer);
      const x = (n % count + value(1)) / count * metres, y = (Math.floor(n / count) + value(2)) / count * metres, angle = 2 * Math.PI * value(3);
      const { length, radius, uneven } = markAt(part => value(3 + part));
      // A line with round ends, thinner towards them; without length a dot.
      const dx = Math.cos(angle), dy = Math.sin(angle), reach = length + radius * (1 + uneven) + soft;
      for (let j = Math.floor((y - reach) / pixel); j <= (y + reach) / pixel; j++) for (let i = Math.floor((x - reach) / pixel); i <= (x + reach) / pixel; i++) {
        const px = (i + 0.5) * pixel - x, py = (j + 0.5) * pixel - y, along = clamp(px * dx + py * dy, 0, length);
        const cells = Math.round(200 * metres), wobble = uneven * (noise(mod(i, side) / side, mod(j, side) / side, cells, cells, 21) - 0.5);
        const width = radius * (length ? 0.4 + 0.6 * Math.sin(Math.PI * along / length) : 1) * (1 + wobble);
        const at = mod(j, side) * side + mod(i, side);
        values[at] = Math.max(values[at], 1 - ramp(Math.hypot(px - along * dx, py - along * dy), width - soft / 2, width + soft / 2));
      }
    }
  });
  return (u, v) => values[Math.floor(mod(v, 1) * side) * side + Math.floor(mod(u, 1) * side)];
};
// Worn paint, down to the metal: scratches and chips.
const wear = marks(0.5, [
  { count: 9, markAt: value => ({ length: mix(0.006, 0.035, value(1) ** 2), radius: mix(0.0008, 0.0014, value(2)), uneven: 0.4 }) },
  { count: 7, markAt: value => ({ length: 0, radius: mix(0.0012, 0.0045, value(1) ** 2), uneven: 1.2 }) },
]);
// Painted steel, worn: faded paint, flaked off in patches down to an older, darker coat, and to the metal in the middle of the
// worst ones. grey, height (metres), roughness and metal (0 or 1) at a spot. top = grey of the upper coat; flaked and bare = how
// much must be worn (0..1) for the older coat and the metal to show.
const wornPaint = ({ metres, scratches, top, flaked, bare, seed }) => {
  const cells = perMetre => Math.round(perMetre * metres);
  const layer = (u, v, perMetre, part) => noise(u, v, cells(perMetre), cells(perMetre), seed + part) - 0.5;
  const worn = drawn((u, v) => 0.5 + 0.9 * (0.5 * layer(u, v, 36, 1) + 0.3 * layer(u, v, 84, 2) + 0.2 * layer(u, v, 200, 3)) / 0.5);
  const fade = drawn((u, v) => 0.5 * layer(u, v, 12, 4) + 0.3 * layer(u, v, 44, 5) + 0.2 * layer(u, v, 200, 6));
  const old = (u, v) => ramp(worn(u, v), flaked, flaked + 0.025);
  const metal = (u, v) => Math.max(scratches(u, v), ramp(worn(u, v), bare, bare + 0.025));
  return {
    grey: (u, v) => mix(mix(top + 130 * fade(u, v), 128 + 50 * fade(u, v), old(u, v)), 250 + 10 * fade(u, v), metal(u, v)),
    height: (u, v) => 0.0001 * fade(u, v) - 0.00015 * old(u, v) - 0.0001 * metal(u, v),
    roughness: (u, v) => mix(mix(0.5 - 0.2 * fade(u, v), 0.7, old(u, v)), 0.35, metal(u, v)),
    metal,
  };
};
const railPaint = wornPaint({ metres: 0.5, scratches: wear, top: 155, flaked: 0.78, bare: 0.92, seed: 60 });
const rungPaint = wornPaint({ metres: 0.25, scratches: () => 0, top: 178, flaked: 0.7, bare: 0.79, seed: 70 });
// Air bubbles in the surface of concrete.
const pores = marks(1, [{ count: 16, markAt: value => ({ length: 0, radius: mix(0.0015, 0.005, value(1) ** 3), uneven: 0.8 }) }]);
// Lines along a strip: 1 in a groove, 0 beside it. One lies on the image's edge, where the middle of the strip is. count = lines
// per repeat; from and to = where the side of a groove begins and ends, metres from its middle.
const grooves = (metres, count, from, to) => v => { const inV = mod(v * count, 1); return 1 - ramp(Math.min(inV, 1 - inV) / count * metres, from, to); };
const groove = grooves(0.25, 20, 0.001, 0.0025);         // three on the edge of a step, 4 cm deep
const rungGroove = grooves(0.25, 26, 0.0006, 0.0018);    // three on a rung, 3 cm thick
// Wood of a single board, the grain to the right: bands of rings, bent a little, and short dark fibres along them, 0 to 1.
const rings = (u, v) => 0.5 + 0.5 * Math.sin(2 * Math.PI * (22 * v + 2.4 * noise(u, v, 2, 5, 81) + 0.8 * noise(u, v, 5, 14, 82)));
const fibres = drawn((u, v) => ramp(noise(u, v, 18, 256, 83), 0.72, 0.95));
const doorWood = {
  grey: (u, v) => 250 - 28 * rings(u, v) ** 2 + 24 * (noise(u, v, 5, 90, 84) - 0.5) + 14 * (noise(u, v, 3, 9, 85) - 0.5) - 26 * fibres(u, v),
  height: (u, v) => 0.0006 * noise(u, v, 14, 48, 86) + 0.0002 * noise(u, v, 5, 90, 84) - 0.00015 * fibres(u, v),
  roughness: (u, v) => 0.62 + 0.06 * rings(u, v) + 0.1 * fibres(u, v),
};
// Panelled door leaf: a sunken panel with a raised middle, framed by upright boards at the sides and boards across between them.
// The image isn't repeated but fitted to a part of a leaf. Parts lie above one another, so the board across at the top and the one
// at the bottom make a single wide one there. Widths in metres.
const PANEL = { metres: 0.85, stile: 0.115, rail: 0.095, drop: 0.018, flat: 0.028, rise: 0.075 };
const panelAt = (u, v) => {
  const x = Math.min(u, 1 - u) * PANEL.metres, y = Math.min(v, 1 - v) * PANEL.metres;
  const inside = Math.min(x - PANEL.stile, y - PANEL.rail); // how far inside the opening for the panel
  const isRail = inside <= 0 && x >= PANEL.stile;
  // Each board is another piece of the wood, with the grain along it.
  const [along, across] = isRail ? [u, v] : inside > 0 ? [v + 0.31, u + 0.13] : [v, u + (u < 0.5 ? 0 : 0.47)];
  const joint = inside <= 0 && y < PANEL.rail ? Math.abs(x - PANEL.stile) : 1; // distance to the joint between two boards of the frame
  return { inside, along, across, groove: 1 - ramp(joint, 0.001, 0.005) };
};
// 1 at the bottom of the groove around the panel, 0 away from it.
const panelGroove = inside => ramp(inside, PANEL.drop * 0.4, PANEL.drop) * (1 - ramp(inside, PANEL.flat, PANEL.flat + 0.012));

// --- Patterns. metres = size of one repeat, only for turning widths in metres into repeats.
// height = relief in metres (more is nearer to the viewer); slopes should span 2 pixels or more, or they flicker.
// roughness = 0 (mirror) to 1 (matt). specular = strength of reflection, 0 to 1 for 0 to 8 %; 0.25 is an ordinary matt surface.
// metalness = 0 to 1; left out where nothing is metal. minBrightness = instead of MIN_BRIGHTNESS, where the tint makes up for it.
const patterns = [
  { name: 'Wallpaper', metres: 1, tint: [205, 190, 150], grey: u => {
    const stripe = mod(u * 8, 2), line = Math.min(mod(u * 8, 1), 1 - mod(u * 8, 1)) / 8;
    if (line < 0.004) return 205;
    return stripe < 1 ? 250 : 233;
  }, height: u => {
    // Every other stripe is raised; its edges are 8 mm wide.
    const at = mod(u * 8, 2) / 8;
    return 0.0003 * (ramp(at, -0.004, 0.004) - ramp(at, 0.121, 0.129) + ramp(at, 0.246, 0.254));
  }, roughness: u => mod(u * 8, 2) < 1 ? 0.6 : 0.75, specular: u => mod(u * 8, 2) < 1 ? 0.3 : 0.2 },
  { name: 'Ceiling', metres: 2, tint: [235, 235, 230], grey: (u, v) =>
    244 + 14 * (noise(u, v, 128, 128, 1) - 0.5) + 14 * (noise(u, v, 256, 256, 2) - 0.5) + 6 * (noise(u, v, 8, 8, 3) - 0.5),
  height: (u, v) => 0.0008 * noise(u, v, 128, 128, 1) + 0.0002 * noise(u, v, 256, 256, 2), roughness: () => 0.9, specular: () => 0.2 },
  { name: 'FloorWood', metres: 2, tint: [150, 105, 65], grey: (u, v) => {
    const plank = plankAt(u, v);
    if (plank.edge * 2 < 0.004) return 130;
    const id = plank.row * 2 + plank.column;
    return 241 + 22 * (hash(id, 0, 4) - 0.5) + 16 * (noise(u, v, 6, 128, 5 + id % 3) - 0.5) + 8 * (noise(u, v, 24, 256, 9) - 0.5);
  }, height: (u, v) => -0.002 * (1 - ramp(plankAt(u, v).edge * 2, 0.002, 0.010)) + 0.0002 * noise(u, v, 24, 256, 9),
  roughness: (u, v) => {
    const plank = plankAt(u, v);
    return plank.edge * 2 < 0.004 ? 0.9 : 0.6 + 0.15 * hash(plank.row * 2 + plank.column, 0, 17);
  }, specular: (u, v) => plankAt(u, v).edge * 2 < 0.004 ? 0.1 : 0.2 },
  { name: 'Roof', metres: 1, tint: [140, 60, 45], grey: (u, v) => {
    const tile = roofAt(u, v);
    if (tile.left < 0.045) return 175;
    if (tile.side < 0.0056) return 185;
    return 250 - 14 * hash(tile.id, 0, 11);
  }, height: (u, v) => {
    // Each tile rises by 15 mm towards its end, where it lies on the next one, and has a groove at its sides.
    const tile = roofAt(u, v), rise = 0.015;
    return Math.max(rise * (1 - tile.left), rise * (1 - ramp(tile.below / TILE_ROWS, 0, 0.012))) - 0.003 * (1 - ramp(tile.side, 0.001, 0.009));
  }, roughness: (u, v) => 0.65 + 0.1 * (hash(roofAt(u, v).id, 0, 18) - 0.5), specular: () => 0.35 },
  { name: 'Facade', metres: 1, tint: [170, 160, 145], grey: (u, v) => {
    const brick = brickAt(u, v);
    if (brick.edge < 0.005) return 188;
    return 244 + 18 * (hash(brick.row * 4 + brick.column, 0, 12) - 0.5) + 12 * (noise(u, v, 64, 64, 13) - 0.5);
  }, height: (u, v) => -0.005 * (1 - ramp(brickAt(u, v).edge, 0.003, 0.011)) + 0.0008 * noise(u, v, 64, 64, 13),
  roughness: (u, v) => mix(0.95, 0.85, ramp(brickAt(u, v).edge, 0.003, 0.011)),
  specular: (u, v) => mix(0.15, 0.25, ramp(brickAt(u, v).edge, 0.003, 0.011)) },
  { name: 'Fundament', metres: 2, tint: [63, 143, 127], grey: (u, v) => {
    const block = blockAt(u, v);
    if (block.edge * 2 < 0.01) return 165;
    const pit = noise(u, v, 96, 96, 14) > 0.9 ? 22 : 0;
    return 243 + 12 * (hash(block.row * 2 + block.column, 0, 15) - 0.5) + 14 * (noise(u, v, 12, 12, 16) - 0.5) - pit;
  }, height: (u, v) => -0.010 * (1 - ramp(blockAt(u, v).edge * 2, 0.006, 0.026)) - 0.002 * ramp(noise(u, v, 96, 96, 14), 0.7, 1),
  roughness: () => 0.9, specular: (u, v) => blockAt(u, v).edge * 2 < 0.01 ? 0.15 : 0.25 },
  { name: 'Plain', metres: 1, tint: [128, 128, 128], grey: (u, v) => {
    const toLine = n => Math.min(...[u, v].map(t => Math.abs(t * n - Math.round(t * n)) / n));
    return toLine(1) < 0.004 ? 215 : toLine(4) < 0.002 ? 234 : 250;
  }, height: () => 0, roughness: () => 0.7, specular: () => 0.25 },
  // The next three are for stairs and ladders, whose parts have any size: no joints and no direction.
  { name: 'Concrete', metres: 1, tint: [150, 150, 150], grey: (u, v) =>
    242 + 16 * (noise(u, v, 7, 7, 31) - 0.5) + 10 * (noise(u, v, 19, 19, 32) - 0.5) + 10 * (noise(u, v, 128, 128, 33) - 0.5) - 50 * pores(u, v),
  height: (u, v) => 0.0003 * noise(u, v, 128, 128, 33) + 0.0002 * noise(u, v, 64, 64, 35) - 0.001 * pores(u, v),
  roughness: () => 0.9, specular: () => 0.25 },
  { name: 'StairsEdge', metres: 0.25, tint: [104, 104, 108], minBrightness: 0.5, grey: (u, v) =>
    mix(236 + 34 * (noise(u, v, 64, 64, 41) - 0.5) + 16 * (noise(u, v, 30, 30, 42) - 0.5), 140, groove(v)),
  height: (u, v) => mix(0.0005 * noise(u, v, 64, 64, 41), -0.001, groove(v)), roughness: () => 0.95, specular: () => 0.2 },
  // Images only darken the tint, and metal must be brighter than the paint: so the tint is that of the metal, and tint and
  // average grey of the paint together give the ladder's colour, 110 120 135.
  { name: 'PaintedSteel', metres: 0.5, tint: [176, 190, 214], minBrightness: 0.3, grey: railPaint.grey, height: railPaint.height,
  roughness: railPaint.roughness, specular: () => 0.3, metalness: railPaint.metal },
  { name: 'PaintedRung', metres: 0.25, tint: [176, 190, 214], minBrightness: 0.3, grey: (u, v) => mix(rungPaint.grey(u, v), 95, rungGroove(v)),
  height: (u, v) => rungPaint.height(u, v) - 0.0007 * rungGroove(v), roughness: (u, v) => mix(rungPaint.roughness(u, v), 0.8, rungGroove(v)),
  specular: () => 0.3, metalness: (u, v) => rungPaint.metal(u, v) * (1 - rungGroove(v)) },
  // For the boards of doors and windows, which have any size: grain along them, but no joints.
  { name: 'DoorWood', metres: 1, tint: [90, 60, 35], ...doorWood, specular: () => 0.25 },
  { name: 'DoorPanel', metres: PANEL.metres, tint: [112, 75, 44], grey: (u, v) => {
    const { inside, along, across, groove } = panelAt(u, v);
    return doorWood.grey(along, across) + 5 - 60 * groove - 55 * panelGroove(inside);
  }, height: (u, v) => {
    const { inside, along, across, groove } = panelAt(u, v);
    return doorWood.height(along, across) - 0.0015 * groove - 0.012 * ramp(inside, 0, PANEL.drop) + 0.009 * ramp(inside, PANEL.flat, PANEL.rise);
  }, roughness: (u, v) => {
    const { along, across } = panelAt(u, v);
    return doorWood.roughness(along, across);
  }, specular: () => 0.25 },
  { name: 'PaintedWood', metres: 0.5, tint: [200, 200, 200], grey: (u, v) =>
    244 + 6 * (noise(u, v, 12, 36, 91) - 0.5) + 5 * (noise(u, v, 5, 110, 92) - 0.5) + 8 * (noise(u, v, 4, 5, 93) - 0.5),
  height: (u, v) => 0.0004 * noise(u, v, 12, 36, 91) + 0.00015 * noise(u, v, 5, 110, 92),
  roughness: (u, v) => 0.58 + 0.06 * (noise(u, v, 4, 5, 93) - 0.5), specular: () => 0.3 },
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

// --- Maps made from a pattern's height and roughness.
// Averages a value over the samples of every pixel.
const sample = valueAt => {
  const values = new Float64Array(SIZE * SIZE);
  for (let y = 0; y < SIZE; y++) for (let x = 0; x < SIZE; x++) {
    let sum = 0;
    for (let j = 0; j < SAMPLES; j++) for (let i = 0; i < SAMPLES; i++) sum += valueAt((x + (i + 0.5) / SAMPLES) / SIZE, (y + (j + 0.5) / SAMPLES) / SIZE);
    values[y * SIZE + x] = sum / SAMPLES ** 2;
  }
  return values;
};
const wrapped = (values, x, y) => values[(y & (SIZE - 1)) * SIZE + (x & (SIZE - 1))]; // SIZE is a power of two
// Normal of the surface at a pixel: x to the right, y up, z towards the viewer.
const normalAt = (height, metres, x, y) => {
  const step = 2 * metres / SIZE;
  const right = (wrapped(height, x + 1, y) - wrapped(height, x - 1, y)) / step;
  const up = (wrapped(height, x, y - 1) - wrapped(height, x, y + 1)) / step;
  const ease = MAX_SLOPE / Math.max(Math.hypot(right, up), MAX_SLOPE), length = Math.hypot(right * ease, up * ease, 1);
  return [-right * ease / length, -up * ease / length, 1 / length];
};
// Share of the light from all around that reaches a pixel, 0..1: looks for the highest rise in each direction.
const openAt = (height, metres, x, y) => {
  const pixel = metres / SIZE, reach = Math.round(AO_RADIUS / pixel), own = wrapped(height, x, y);
  let blocked = 0;
  for (let direction = 0; direction < AO_DIRECTIONS; direction++) {
    const angle = 2 * Math.PI * direction / AO_DIRECTIONS, dx = Math.cos(angle), dy = Math.sin(angle);
    let steepest = 0;
    for (let distance = 1; distance <= reach; distance++) {
      const rise = wrapped(height, x + Math.round(dx * distance), y + Math.round(dy * distance)) - own;
      steepest = Math.max(steepest, rise / (distance * pixel));
    }
    blocked += steepest ** 2 / (1 + steepest ** 2); // the squared sine of the horizon's angle
  }
  return 1 - blocked / AO_DIRECTIONS;
};

// Stored pixel of a map: normals from -1..1, everything else from 0..1.
const mapPixel = (suffix, value) => suffix === 'N' ? value.map(part => 127.5 + 127.5 * part) : [255 * value, 255 * value, 255 * value];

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
  if (brightness < (pattern.minBrightness ?? MIN_BRIGHTNESS)) throw new Error(`${pattern.name} is too dark.`);
  writePng(path.join(out, `${pattern.name}.png`), SIZE, SIZE, (x, y) => {
    const grey = toStored(pattern.light[y * SIZE + x]);
    return [grey, grey, grey];
  });
  const height = sample(pattern.height), roughness = sample(pattern.roughness), specular = sample(pattern.specular);
  const everywhere = valueAt => Array.from({ length: SIZE * SIZE }, (_, index) => valueAt(index % SIZE, Math.floor(index / SIZE)));
  pattern.maps = {
    N: everywhere((x, y) => normalAt(height, pattern.metres, x, y)),
    R: roughness,
    AO: everywhere((x, y) => openAt(height, pattern.metres, x, y)),
    S: specular,
    ...(pattern.metalness && { M: sample(pattern.metalness) }),
  };
  for (const [suffix, values] of Object.entries(pattern.maps))
    writePng(path.join(out, `${pattern.name}_${suffix}.png`), SIZE, SIZE, (x, y) => mapPixel(suffix, values[y * SIZE + x]));
}

// Overview: one row per pattern in the order above. Columns: tinted colour, normals, roughness, AO, specular, metalness (black: none), lit preview.
const SHRINK = 2, CELL = SIZE / SHRINK, GAP = 8, COLUMNS = ['colour', 'N', 'R', 'AO', 'S', 'M', 'lit'];
// Light a viewer in front of the pattern sees: a lamp to the upper left, half a repeat in front, and light from all around.
const lit = (pattern, x, y) => {
  const index = y * SIZE + x, albedo = pattern.tint.map(channel => toLinear(channel) * pattern.light[index]);
  const toLamp = [0.3 - x / SIZE, y / SIZE - 0.3, 0.5], distance = Math.hypot(...toLamp), lamp = toLamp.map(part => part / distance);
  const half = [lamp[0], lamp[1], lamp[2] + 1], halfLength = Math.hypot(...half), normal = pattern.maps.N[index];
  const facing = Math.max(0, normal[0] * lamp[0] + normal[1] * lamp[1] + normal[2] * lamp[2]);
  const towardsHalf = Math.max(0, normal[0] * half[0] + normal[1] * half[1] + normal[2] * half[2]) / halfLength;
  const spread = pattern.maps.R[index] ** 4; // GGX: the square of the squared roughness
  const highlight = spread / (4 * (towardsHalf ** 2 * (spread - 1) + 1) ** 2), metalness = pattern.maps.M?.[index] ?? 0;
  const power = 0.35 * facing / distance ** 2;
  // Metal has no matt colour; it reflects in its colour instead.
  return albedo.map(channel => toStored(Math.min(1, channel * ((1 - metalness) * power + 0.25 * pattern.maps.AO[index])
    + power * highlight * mix(0.08 * pattern.maps.S[index], channel, metalness))));
};
const overviewPixel = (pattern, column, x, y) =>
  column === 'colour' ? pattern.tint.map(channel => toStored(toLinear(channel) * pattern.light[y * SIZE + x]))
    : column === 'lit' ? lit(pattern, x, y) : pattern.maps[column] ? mapPixel(column, pattern.maps[column][y * SIZE + x]) : [0, 0, 0];
writePng(path.join(__dirname, '../../img/patterns.png'), COLUMNS.length * (CELL + GAP) - GAP, patterns.length * (CELL + GAP) - GAP, (x, y) => {
  const inX = x % (CELL + GAP), inY = y % (CELL + GAP);
  if (inX >= CELL || inY >= CELL) return [255, 255, 255];
  const pattern = patterns[Math.floor(y / (CELL + GAP))], column = COLUMNS[Math.floor(x / (CELL + GAP))], sum = [0, 0, 0];
  for (let j = 0; j < SHRINK; j++) for (let i = 0; i < SHRINK; i++)
    overviewPixel(pattern, column, inX * SHRINK + i, inY * SHRINK + j).forEach((value, channel) => { sum[channel] += value / SHRINK ** 2; });
  return sum;
});
