// Renders ../facing-tab.html: the facing tab on debug entity boxes (UNDERTAKING_03.md, "Pieces by key").
// The page is static (no script, no web fonts): this script computes the SVG drawings and writes the whole page.
// Usage, from the repository root: node LostInLimbo.LevelGen/Docs/Map/undertakings/03/pages/src/render-tab.js
// Optional argument: another output path.
const fs = require('fs');
const path = require('path');
const shade = (hex, k) => {
  const n = parseInt(hex.slice(1), 16);
  const c = [n >> 16, (n >> 8) & 255, n & 255].map(v => Math.round(Math.min(255, v * k)));
  return '#' + c.map(v => v.toString(16).padStart(2, '0')).join('');
};
const r = v => Math.round(v * 10) / 10;
// Isometric
const S = 230, OX = 250, OY = 300, C = Math.cos(Math.PI / 6);
const P = (x, y, z) => [r(OX + (x - y) * C * S), r(OY + (x + y) * 0.5 * S - z * S)];
const poly = (pts, fill) => `<polygon points="${pts.map(p => P(...p).join(',')).join(' ')}" fill="${fill}" stroke="#00000059" stroke-width="1"/>`;
const box = (x0, y0, z0, x1, y1, z1, col) =>
  poly([[x0, y0, z1], [x1, y0, z1], [x1, y1, z1], [x0, y1, z1]], shade(col, 1.15)) +
  poly([[x1, y0, z0], [x1, y1, z0], [x1, y1, z1], [x1, y0, z1]], shade(col, 0.95)) +
  poly([[x0, y1, z0], [x1, y1, z0], [x1, y1, z1], [x0, y1, z1]], shade(col, 0.8));
const arrow = (from, to, label, dx, dy) => {
  const a = P(...from), b = P(...to);
  return `<line x1="${a[0]}" y1="${a[1]}" x2="${b[0]}" y2="${b[1]}" stroke="currentColor" stroke-width="1.5" marker-end="url(#ah)"/>` +
    `<text class="lbl" x="${r(b[0] + dx)}" y="${r(b[1] + dy)}">${label}</text>`;
};
const chair = '#e8862a', w = 0.5, d = 0.5, h = 0.9;
const x0 = -w / 2, x1 = w / 2, y0 = -d / 2, y1 = d / 2;
const tw = w * 0.3, th = h * 0.3, td = 0.03;
const lab = P(-tw / 2, y1 + td, h / 2 + th / 2), tip = P(0, y1 + td, h / 2 + th / 4);
const iso =
  `<defs><marker id="ah" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0,0 L10,5 L0,10 z" fill="currentColor"/></marker></defs>` +
  poly([[-0.55, -0.55, 0], [0.55, -0.55, 0], [0.55, 0.55, 0], [-0.55, 0.55, 0]], '#7882962e') +
  box(x0, y0, 0, x1, y1, h, chair) +
  box(-tw / 2, y1, h / 2 - th / 2, tw / 2, y1 + td, h / 2 + th / 2, shade(chair, 0.4)) +
  arrow([0.42, -0.42, 0], [0.75, -0.42, 0], '+X', 6, 4) +
  arrow([-0.42, 0.42, 0], [-0.42, 0.75, 0], '+Y (front)', -40, 18) +
  arrow([0.42, -0.42, 0], [0.42, -0.42, 0.35], 'Z up', 6, 0) +
  `<text class="lbl" x="${r(lab[0] - 120)}" y="${r(lab[1] - 34)}">tab on the +Y face</text>` +
  `<line x1="${r(lab[0] - 60)}" y1="${r(lab[1] - 30)}" x2="${tip[0]}" y2="${tip[1]}" stroke="currentColor" stroke-width="1"/>` +
  `<text class="mut" x="20" y="400">debug.ent.chair, rotation 0</text>`;
// Plan
const Q = 70, PX = 50, PY = 395;
const sx = x => r(PX + x * Q), sy = y => r(PY - y * Q);
let g = '';
for (let x = 0; x <= 6; x++) g += `<line class="grid" x1="${sx(x)}" y1="${sy(0)}" x2="${sx(x)}" y2="${sy(5)}"/>`;
for (let y = 0; y <= 5; y++) g += `<line class="grid" x1="${sx(0)}" y1="${sy(y)}" x2="${sx(6)}" y2="${sy(y)}"/>`;
const wall = (a, b, c, e) => `<line class="wall" x1="${sx(a)}" y1="${sy(b)}" x2="${sx(c)}" y2="${sy(e)}"/>`;
g += wall(0, 0, 6, 0) + wall(6, 0, 6, 5) + wall(6, 5, 5, 5) + wall(4, 5, 0, 5) + wall(0, 5, 0, 4) + wall(0, 3, 0, 0);
// Window in the +Y wall, x 4..5: frame ends, glass pane between.
g += `<rect x="${sx(4)}" y="${sy(5) - 3}" width="${Q}" height="6" class="winframe"/>`;
g += `<line x1="${sx(4) + 4}" y1="${sy(5)}" x2="${sx(5) - 4}" y2="${sy(5)}" class="glass"/>`;
g += `<text class="mut" x="${sx(4.5)}" y="${sy(5) - 10}" text-anchor="middle">window</text>`;
g += `<text class="mut" x="${sx(0) - 40}" y="${sy(3.5) + 4}">door</text>`;
const item = (x, y, w, d, deg, col, tab, label, lx, ly) => {
  const ww = r(w * Q), dd = r(d * Q);
  let s = `<g transform="translate(${sx(x)},${sy(y)}) rotate(${-deg})">` +
    `<rect x="${r(-ww / 2)}" y="${r(-dd / 2)}" width="${ww}" height="${dd}" fill="${col}" stroke="#00000066"/>`;
  if (tab) { const t = r(Math.max(ww * 0.3, 10)); s += `<rect x="${r(-t / 2)}" y="${r(-dd / 2 - 7)}" width="${t}" height="7" fill="${shade(col, 0.4)}"/>`; }
  s += `</g>`;
  if (label) s += `<text class="lbl" x="${r(sx(x) + lx)}" y="${r(sy(y) + ly)}" text-anchor="middle">${label}</text>`;
  return s;
};
g += item(2, 3, 2, 2, 0, '#b3263a', false, 'carpet', 0, -52);
g += item(2.5, 2.5, 0.6, 0.6, 0, '#2fb35a', false, '', 0, 0);
g += `<path d="M${sx(2.5)},${sy(2.5) + 9} L${sx(2.5)},${sy(2.5) - 26}" stroke="#1d7a3c" stroke-width="3" marker-end="url(#ah2)"/>`;
g += `<text class="lbl" x="${sx(2.5)}" y="${sy(2.5) + 38}" text-anchor="middle">spawn</text>`;
g += item(1.5, 0.3, 1.0, 0.6, 0, '#6b4220', true, 'wardrobe', 0, -30);
g += item(4.5, 3.0, 1.6, 0.8, 90, '#a0682e', true, 'table', -52, 4);
g += item(3.5, 4.5, 0.5, 0.5, 180, '#e8862a', true, 'chair', 0, -24);
g += item(5.975, 1.5, 0.8, 0.05, 90, '#2c5bd6', true, 'painting', -46, 4);
g += `<text class="mut" x="${sx(6) - 4}" y="${sy(0) + 30}" text-anchor="end">+X &#8594;</text><text class="mut" x="${sx(0) - 8}" y="${sy(5) - 10}">&#8593; +Y</text>`;
const plan = `<defs><marker id="ah2" viewBox="0 0 10 10" refX="5" refY="5" markerWidth="5" markerHeight="5" orient="auto"><path d="M0,0 L10,5 L0,10 z" fill="#1d7a3c"/></marker></defs>` + g;

const html = `<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Facing tab on debug entity boxes</title>
<style>
/* VOICE: engineering datasheet, calm and exact.
   IDEA: a part drawing: one isometric part, one plan view of the assembly.
   PICTURE: the chair box with its tab in isometric; the room in plan showing every tab's direction.
   COLOUR and TYPE: white ground, cobalt title strip, item colours from the debug catalog; system fonts.
   LAYOUT: title strip, two figures side by side above 900px, rules list below. */
:root{color-scheme:light dark;--bg:light-dark(#ffffff,#0a0d18);--ink:light-dark(#111318,#e8eaf2);--muted:light-dark(#5b6170,#9aa1b4);--zone:light-dark(#eef2ff,#141a30);--wall:light-dark(#3a3f4c,#c4c9d6);--grid:light-dark(#dfe4ef,#1f2640)}
:root[data-theme=light]{color-scheme:light}:root[data-theme=dark]{color-scheme:dark}
*{box-sizing:border-box;min-width:0}
body{margin:0;background:var(--bg);color:var(--ink);font:16px/1.55 system-ui,-apple-system,"Segoe UI",sans-serif;overflow-x:clip}
header{background:#1240e0;color:#fff;padding:22px max(5vw,16px)}
h1{font-weight:600;font-size:clamp(26px,4vw,40px);line-height:1.05;margin:0;text-wrap:balance}
header p{margin:8px 0 0;max-width:68ch;opacity:.92}
.band{padding:clamp(24px,4vw,48px) max(5vw,16px);max-width:1240px;margin:0 auto}
.figs{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr);gap:24px}
@media(max-width:900px){.figs{grid-template-columns:minmax(0,1fr)}}
figure{margin:0;background:var(--zone);border-radius:6px;padding:16px}
figure svg{display:block;width:100%;height:auto;color:var(--ink)}
figcaption{font-size:14px;color:var(--muted);margin-top:10px}
h2{font-weight:600;font-size:22px;line-height:1.2;margin:0 0 12px}
ul{margin:0;padding-left:1.2em;max-width:72ch}
li{margin:6px 0}
.lbl{font-size:13px;font-weight:500;fill:var(--ink)}
.mut{font-size:12px;fill:var(--muted)}
.grid{stroke:var(--grid)}
.wall{stroke:var(--wall);stroke-width:5;stroke-linecap:square}
.winframe{fill:var(--zone);stroke:var(--wall);stroke-width:1.5}
.glass{stroke:#5fb4e8;stroke-width:3}
</style>
</head>
<body>
<header>
  <h1>The facing tab: which way an entity box points</h1>
  <p>Debug entities are plain boxes, so rotation is invisible. A small darker tab on the box's local +Y face shows its front.</p>
</header>
<div class="band">
  <div class="figs">
    <figure>
      <svg viewBox="0 0 520 420" role="img" aria-label="Isometric view of the chair box with a darker tab on its local +Y face">${iso}</svg>
      <figcaption>The chair (0.5 &#215; 0.5 &#215; 0.9 m) in isometric view. The tab sits in the middle of the +Y face: 30% of the face's width and height, 3 cm deep, in the box's colour, much darker.</figcaption>
    </figure>
    <figure>
      <svg viewBox="0 0 520 440" role="img" aria-label="Plan view of a 6 by 5 room: each item's tab shows where it faces">${plan}</svg>
      <figcaption>A 6 &#215; 5 room seen from above (tabs drawn larger than real to be visible). The wardrobe and painting face into the room (the window in the top wall stays clear: wall items may not cover openings); the table and chair show their random quarter turns. The carpet has no tab; the spawn uses its own arrow.</figcaption>
    </figure>
  </div>
</div>
<div class="band">
  <h2>Tab rules (proposal for UNDERTAKING_03)</h2>
  <ul>
    <li><b>Where:</b> centred on the local +Y face of the type box, at mid-height of the box.</li>
    <li><b>Size:</b> 30% of the face's width and 30% of its height; 3 cm deep, outside the box. For thin items (painting, clock) the same rule gives a small bump on the picture side.</li>
    <li><b>Colour:</b> the item's colour darkened (about 40% of its brightness), so it reads on any item.</li>
    <li><b>Which items:</b> every entity box except the carpet (it lies flat; its turn does not matter). The spawn keeps its arrow instead.</li>
    <li><b>Why +Y:</b> it is the entity forward axis in the library. Wall items and the wardrobe are turned so +Y points into the room, so their tab always faces you from inside.</li>
  </ul>
</div>
</body>
</html>
`;
const out = process.argv[2] || path.join(__dirname, '..', 'facing-tab.html');
fs.writeFileSync(out, html);
console.log(`${out}: ${html.length} bytes`);
