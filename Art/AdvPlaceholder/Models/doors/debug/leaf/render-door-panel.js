// Renders the images of the shared material `wood/door_panel`, which the leaf of a door shows once on each half of its faces:
// a sunken panel with a raised middle, framed by boards. Grey, because the editor tints them with the colour in the theme catalog.
// Writes door_panel_color.png (grey, sRGB) and four maps of plain values: _normal (green up), _roughness, _ao and _specular
// (strength of reflection, 0 to 1 for 0 to 8 %).
// Usage, from any folder: node Art/AdvPlaceholder/Models/doors/debug/leaf/render-door-panel.js
// Optional argument: output folder (default: the material's folder in Resources). Afterwards build the editor and restart it.
// Nothing here is random: the same script always gives the same pictures.
// It comes from render-patterns.js of the library repository, which makes the patterns of walls, floors and door frames.
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const SIZE = 512;        // pixels per side, a power of two
const SAMPLES = 4;       // samples per pixel and axis, against jagged edges
const MIN_BRIGHTNESS = 0.8; // average brightness (linear) the image must keep, or its tint gets too dark

const MAX_SLOPE = 1;     // steepest relief in the normal map (45 degrees): steeper spots would catch light on walls that face away from it
const AO_RADIUS = 0.05;  // how far away a rise still blocks light, metres
const AO_DIRECTIONS = 16;

const NAME = 'door_panel';
const root = path.resolve(__dirname, '../../../../../..'); // of the editor repository
const out = path.resolve(process.argv[2] ||
  path.join(root, 'LostInLimbo.LevelEditor.Game/Resources/Game/AdvPlaceholder/Materials/wood', NAME));

// --- Colour: greys are given as stored (sRGB) 0..255, but averaged as light (linear).
const toLinear = v => { v /= 255; return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4; };
const toStored = v => 255 * (v <= 0.0031308 ? v * 12.92 : 1.055 * v ** (1 / 2.4) - 0.055);

// --- Helpers. All coordinates are in images: 0..1 is the whole image, u to the right, v down.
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
// Smooth noise 0..1 that repeats with the image; nu and nv are its cells per image.
const noise = (u, v, nu, nv, seed) => {
  const x = u * nu, y = v * nv, x0 = Math.floor(x), y0 = Math.floor(y), fx = smooth(x - x0), fy = smooth(y - y0);
  const at = (i, j) => hash(mod(x0 + i, nu), mod(y0 + j, nv), seed);
  return mix(mix(at(0, 0), at(1, 0), fx), mix(at(0, 1), at(1, 1), fx), fy);
};
// Rises from 0 at a to 1 at b, without a kink at either end.
const ramp = (x, a, b) => smooth(clamp((x - a) / (b - a), 0, 1));
// A value that is slow to work out, drawn once at the resolution of the samples, as every map asks for it.
const drawn = valueAt => {
  const side = SIZE * SAMPLES, values = new Float32Array(side * side);
  for (let j = 0; j < side; j++) for (let i = 0; i < side; i++) values[j * side + i] = valueAt((i + 0.5) / side, (j + 0.5) / side);
  return (u, v) => values[Math.floor(mod(v, 1) * side) * side + Math.floor(mod(u, 1) * side)];
};

// --- Wood of a single board, the grain to the right: bands of rings, bent a little, and short dark fibres along them, 0 to 1.
// The same as the pattern DoorWood of frame and lining (render-patterns.js); change both, or leaf and frame no longer match.
const rings = (u, v) => 0.5 + 0.5 * Math.sin(2 * Math.PI * (22 * v + 2.4 * noise(u, v, 2, 5, 81) + 0.8 * noise(u, v, 5, 14, 82)));
const fibres = drawn((u, v) => ramp(noise(u, v, 18, 256, 83), 0.72, 0.95));
const doorWood = {
  grey: (u, v) => 250 - 28 * rings(u, v) ** 2 + 24 * (noise(u, v, 5, 90, 84) - 0.5) + 14 * (noise(u, v, 3, 9, 85) - 0.5) - 26 * fibres(u, v),
  height: (u, v) => 0.0006 * noise(u, v, 14, 48, 86) + 0.0002 * noise(u, v, 5, 90, 84) - 0.00015 * fibres(u, v),
  roughness: (u, v) => 0.62 + 0.06 * rings(u, v) + 0.1 * fibres(u, v),
};

// --- Panel: sunken, with a raised middle, framed by upright boards at the sides and boards across between them.
// The images lie above one another on a leaf, so the board across at the top and the one at the bottom make a single wide one
// there. metres = side of the image, only for turning widths in metres into parts of it; the other widths are in metres too.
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

// height = relief in metres (more is nearer to the viewer); slopes should span 2 pixels or more, or they flicker.
// roughness = 0 (mirror) to 1 (matt). specular: 0.25 is an ordinary matt surface.
const greyAt = (u, v) => {
  const { inside, along, across, groove } = panelAt(u, v);
  return doorWood.grey(along, across) + 5 - 60 * groove - 55 * panelGroove(inside);
};
const heightAt = (u, v) => {
  const { inside, along, across, groove } = panelAt(u, v);
  return doorWood.height(along, across) - 0.0015 * groove - 0.012 * ramp(inside, 0, PANEL.drop) + 0.009 * ramp(inside, PANEL.flat, PANEL.rise);
};
const roughnessAt = (u, v) => {
  const { along, across } = panelAt(u, v);
  return doorWood.roughness(along, across);
};
const SPECULAR = 0.25;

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
// pixelAt(index) = the three channels of a pixel, 0..255; pixels are counted by rows.
const writePng = (file, pixelAt) => {
  const raw = Buffer.alloc((SIZE * 3 + 1) * SIZE);
  for (let y = 0, i = 0; y < SIZE; y++) {
    raw[i++] = 0;
    for (let x = 0; x < SIZE; x++) for (const value of pixelAt(y * SIZE + x)) raw[i++] = clamp(Math.round(value), 0, 255);
  }
  const header = Buffer.alloc(13);
  header.writeUInt32BE(SIZE, 0);
  header.writeUInt32BE(SIZE, 4);
  header.set([8, 2, 0, 0, 0], 8);
  fs.mkdirSync(path.dirname(file), { recursive: true });
  fs.writeFileSync(file, Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', header),
    chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]));
};

// --- Maps.
// A value for every pixel, averaged over its samples.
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
const normalAt = (height, x, y) => {
  const step = 2 * PANEL.metres / SIZE;
  const right = (wrapped(height, x + 1, y) - wrapped(height, x - 1, y)) / step;
  const up = (wrapped(height, x, y - 1) - wrapped(height, x, y + 1)) / step;
  const ease = MAX_SLOPE / Math.max(Math.hypot(right, up), MAX_SLOPE), length = Math.hypot(right * ease, up * ease, 1);
  return [-right * ease / length, -up * ease / length, 1 / length];
};
// Share of the light from all around that reaches a pixel, 0..1: looks for the highest rise in each direction.
const openAt = (height, x, y) => {
  const pixel = PANEL.metres / SIZE, reach = Math.round(AO_RADIUS / pixel), own = wrapped(height, x, y);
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

// --- Render.
const light = sample((u, v) => toLinear(clamp(greyAt(u, v), 0, 255)));
const brightness = light.reduce((sum, value) => sum + value, 0) / SIZE ** 2;
if (brightness < MIN_BRIGHTNESS) throw new Error(`The image is too dark: average brightness ${(100 * brightness).toFixed(1)} %.`);

const height = sample(heightAt), roughness = sample(roughnessAt);
const grey = value => [value, value, value];
const images = {
  color: index => grey(toStored(light[index])),
  normal: index => normalAt(height, index % SIZE, Math.floor(index / SIZE)).map(part => 127.5 + 127.5 * part),
  roughness: index => grey(255 * roughness[index]),
  ao: index => grey(255 * openAt(height, index % SIZE, Math.floor(index / SIZE))),
  specular: () => grey(255 * SPECULAR),
};
for (const [suffix, pixelAt] of Object.entries(images)) writePng(path.join(out, `${NAME}_${suffix}.png`), pixelAt);
console.log(`Average brightness ${(100 * brightness).toFixed(1)} %. Written to ${out}`);
