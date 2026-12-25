// The building and furniture textures of the Hearth and Home update, in the same realistic 64 px style as Tools/BlockTextures.
// Everything is painted here; nothing is copied from another game.   node Tools/HomeTextures/paint.js [preview.png]
// Writes one picture, Assets/Resources/Home/home.bytes (a PNG): a grid of sheets, 16 across. A sheet is 2 x 2 blocks and repeats
// without a seam, or holds four separate one-block pictures. It also writes Assets/Scripts/Home/HomeTiles.cs with the sheet numbers.
const { fs, clamp, lerp, smooth, hash, rng, mod, noise, fbm, worley, hex, mix, mul, Sheet, field, lit, png } = require('../BlockTextures/lib.js');
const path = require('path'), n = 64, T = 2, w = n * T, ACROSS = 16;
const root = path.join(__dirname, '../../Assets');
const S = f => new Sheet(n, T).fill(f), H = f => field(w, f);
const relief = (g, k, base) => S((u, v, x, y) => { const l = lit(g, x, y, k); return mul(base(u, v, x, y, g(x, y)), 1 + l * (l > 0 ? 0.5 : 0.58)); });
const grain = (u, v, s, rows = 64) => noise(u, v, 4, rows, s) * 0.6 + noise(u, v, 12, rows, s + 1) * 0.28 + noise(u, v, 2, 14, s + 2) * 0.3;

// ---- wood ------------------------------------------------------------------------------------------------------------
const woods = { oak: [0x6f4f30, 0xb58d5e, 0x8b8272], pine: [0x9a7143, 0xdcb47a, 0xc9a878], rubber: [0x8a5a44, 0xc79076, 0xb09a8c], dark: [0x2c1f17, 0x624633, 0x4b413a] };
const tone = (wd, h, run, x, y) => { const [a, b, c] = woods[wd]; return mix(mul(mix(hex(a), hex(b), clamp(h)), 0.86 + run * 0.26), hex(c), run > 0.6 ? 0.18 : 0.04); };
function planks(wd, s) {
  const at = (x, y) => { const b = Math.floor(y / 16), off = Math.floor(hash(b, 1, s) * n); return [b, mod(x + off, n), hash(b, Math.floor(mod(x + off, w) / n), s + 1)]; };
  const g = H((u, v, x, y) => { const [b, , run] = at(x, y), q = y % 16; return grain(u + run * 0.37 - Math.floor(u + run * 0.37), v, s + 2 + b) + hash(x, y, s + 9) * 0.05 - (q > 14 || q < 1 ? 0.8 : 0); });
  return relief(g, 1.6, (u, v, x, y, h) => {
    const [, j, run] = at(x, y), q = y % 16; let c = tone(wd, h * 1.05 - 0.1, run);
    if (q >= 15) c = mul(c, 0.32); else if (q === 0 || q === 14) c = mul(c, 0.78);
    if (j < 1) c = mul(c, 0.36);
    const nx = Math.min(Math.abs(j - 5), Math.abs(j - n + 5)), ny = Math.min(Math.abs(q - 4), Math.abs(q - 11)), nd = Math.hypot(nx, ny); if (nd < 1.3) c = mul(c, 0.4);
    const kd = Math.hypot((j - 16 - run * 30) * 0.7, q - 7.5); if (run > 0.55 && kd < 4) c = mul(c, 0.55 + 0.12 * kd);
    return c;
  });
}
// a raised panel in a moulded frame, one per block
function panel(wd, s) {
  const f = (x, y) => { const a = Math.min(mod(x, n), n - 1 - mod(x, n)), b = Math.min(mod(y, n), n - 1 - mod(y, n)); return [Math.min(a, b), a < b]; };
  const g = H((u, v, x, y) => { const [d, up] = f(x, y); const gr = (d < 11 && up) || d >= 17 ? grain(v, u, s) : grain(u, v, s + 5); return gr * 0.55 + (d < 11 ? 0.9 : d < 13 ? 0.55 : d < 17 ? 0.1 + (d - 13) * 0.16 : 0.95) - (d < 1 ? 0.6 : 0); });
  return relief(g, 1.5, (u, v, x, y, h) => { const [d] = f(x, y), run = hash(Math.floor(x / n), Math.floor(y / n), s); let c = tone(wd, 0.2 + h * 0.42, run * 0.6 + 0.2); if (d < 1) c = mul(c, 0.5); if (d === 11 || d === 12) c = mul(c, 0.62); return c; });
}
// hewn timber: long grain, adze marks, a few splits; four beams' worth of grain
function beam(wd, s) {
  const g = H((u, v, x, y) => grain(u, v, s, 48) * 1.1 + noise(u, v, 10, 6, s + 4) * 0.35 + hash(x, y, s + 5) * 0.05 - smooth(0.035, 0, Math.abs(noise(u, v, 3, 22, s + 6) - 0.5)) * 0.55 * smooth(0.5, 0.7, noise(u, v, 5, 5, s + 7)));
  return relief(g, 1.9, (u, v, x, y, h) => mul(tone(wd, h * 0.72 - 0.06, 0.3), 0.92));
}
function beamEnds() {
  return S((u, v, x, y) => { const q = Math.floor(x / n) + 2 * Math.floor(y / n), wd = Object.keys(woods)[q], X = x % n - 30, Y = y % n - 34, d = Math.hypot(X, Y) + noise(u, v, 8, 8, 40) * 6; let c = mix(hex(woods[wd][0]), hex(woods[wd][1]), 0.45 + 0.3 * Math.sin(d * 0.95)); const a = Math.atan2(Y, X); if (Math.abs(mod(a, 1.7) - 0.8) < 0.7 / (d + 3) && d > 6) c = mul(c, 0.5); const e = Math.min(x % n, n - 1 - x % n, y % n, n - 1 - y % n); return mul(c, e < 2 ? 0.65 : 1); });
}
// herringbone floor: boards of 8 x 32 px laid in a zigzag
function floor(wd, s) {
  const at = (x, y) => { const X = Math.floor(x / 8), Y = Math.floor(y / 8), k = mod(X - Y, 8); return k < 4 ? { id: hash(mod(X - k, 16), Y, s), a: k * 8 + mod(x, 8), b: mod(y, 8), h: true } : { id: hash(X, mod(Y - (7 - k), 16), s + 1), a: (7 - k) * 8 + mod(y, 8), b: mod(x, 8), h: false }; };
  const g = H((u, v, x, y) => { const p = at(x, y), edge = p.b < 1 || p.a < 1; return (p.h ? grain(u, v, s + 2) : grain(v, u, s + 3)) * 0.8 - (edge ? 0.7 : 0); });
  return relief(g, 1.2, (u, v, x, y, h) => { const p = at(x, y); let c = tone(wd, 0.12 + h * 0.8, p.id); c = mul(c, 0.82 + p.id * 0.3); return p.b < 1 || p.a < 1 ? mul(c, 0.42) : c; });
}
// ---- plaster and stone ------------------------------------------------------------------------------------------------
const plaster = (a, b, s) => { const g = H((u, v, x, y) => fbm(u, v, 6, 6, s, 4, 0.6) * 1.1 + noise(u, v, 14, 5, s + 4) * 0.25 + hash(x, y, s + 5) * 0.06); return relief(g, 1.5, (u, v, x, y, h) => mix(mix(hex(a), hex(b), clamp(h * 1.1 - 0.15)), hex(0x9a8a6c), smooth(0.62, 0.8, fbm(u, v, 3, 3, s + 7, 3)) * 0.3)); };
const moss = (c, u, v, x, y, amt, s) => { const f = fbm(u, v, 5, 5, s, 4, 0.6) + (hash(x, y, s + 1) - 0.5) * 0.16; return mix(c, mix(hex(0x3f5522), hex(0x7f9440), hash(x, y, s + 2)), smooth(0.62 - amt, 0.72 - amt, f) * 0.9); };
function cobble(a, b, mortar, s, mossy) {
  const cell = (u, v) => worley(u + 0.02 * (noise(u, v, 9, 9, s) - 0.5), v + 0.02 * (noise(u, v, 9, 9, s + 1) - 0.5), 8, 9, s + 2, 0.72);
  const g = H((u, v, x, y) => { const c = cell(u, v); return smooth(0.02, 0.24, c.edge) * 1.3 + (fbm(u, v, 14, 14, s + 3, 4, 0.6) - 0.5) * 0.7 + (hash(c.id, 1, s) - 0.5) * 0.3; });
  return relief(g, 1.7, (u, v, x, y, h) => { const c = cell(u, v), t = hash(c.id, 2, s); let q = c.edge < 0.075 ? mul(hex(mortar), 0.75 + hash(x, y, s + 5) * 0.3) : mul(mix(hex(a), hex(b), clamp(t * 0.8 + (h - 1) * 0.35 + 0.1)), 0.86 + hash(x, y, s + 6) * 0.16); return mossy ? moss(q, u, v, x, y, c.edge < 0.12 ? 0.16 : 0.03, s + 20) : q; });
}
// bricks: bw x bh px, running bond
function bricks(a, b, mortar, s, bw, bh, o = {}) {
  const at = (x, y) => { const r = Math.floor(y / bh), X = x + (r % 2) * bw / 2, i = Math.floor(mod(X, w) / bw); return { id: r * 31 + i, a: mod(X, bw), b: y % bh }; };
  const g = H((u, v, x, y) => { const p = at(x, y), j = 0.9 * (noise(u, v, 24, 24, s) - 0.5) * 2, e = Math.min(p.a, bw - 1 - p.a, p.b, bh - 1 - p.b) + j; return smooth(0.2, 2.6, e) * 1.1 + (fbm(u, v, 16, 16, s + 1, 4, 0.6) - 0.5) * (o.rough || 0.55) + (hash(p.id, 3, s) - 0.5) * 0.14; });
  return relief(g, 1.6, (u, v, x, y, h) => { const p = at(x, y), e = Math.min(p.a, bw - 1 - p.a, p.b, bh - 1 - p.b), t = hash(p.id, 4, s); let q = e < 1 ? mul(hex(mortar), 0.8 + hash(x, y, s + 5) * 0.3) : mul(mix(hex(a), hex(b), clamp(t + (h - 1.1) * 0.3)), 0.88 + hash(x, y, s + 6) * 0.16); if (o.burnt && t > 0.86 && e >= 1) q = mul(q, 0.62); if (o.wash) q = mix(q, hex(0xe6e0d2), smooth(0.3, 0.6, fbm(u, v, 5, 5, s + 8, 4)) * 0.75); return o.moss ? moss(q, u, v, x, y, e < 2 ? 0.14 : 0.02, s + 20) : q; });
}
const polished = (a, b, s) => { const g = H((u, v, x, y) => (fbm(u, v, 8, 8, s, 4, 0.55) - 0.5) * 0.5 - (x % n < 1 || y % n < 1 ? 0.9 : 0) + ((x % n) < 3 || (y % n) < 3 ? 0.15 : 0)); return relief(g, 1.2, (u, v, x, y, h) => { const c = mul(mix(hex(a), hex(b), clamp(0.5 + h * 1.4)), 0.95 + hash(x, y, s + 5) * 0.08); return x % n < 1 || y % n < 1 ? mul(c, 0.55) : c; }); };
function paving(s) {   // flagstones of mixed sizes
  const at = (x, y) => { const X = Math.floor(x / n), Y = Math.floor(y / n), a = x % n, b = y % n, flip = (X + Y) % 2; const p = flip ? b : a, q = flip ? a : b; if (p < 40) return q < 24 ? [X * 9 + Y * 31 + 1, p, q, 40, 24] : [X * 9 + Y * 31 + 2, p, q - 24, 40, 40]; return q < 38 ? [X * 9 + Y * 31 + 3, p - 40, q, 24, 38] : [X * 9 + Y * 31 + 4, p - 40, q - 38, 24, 26]; };
  const g = H((u, v, x, y) => { const [id, a, b, W, HH] = at(x, y), e = Math.min(a, W - 1 - a, b, HH - 1 - b) + (noise(u, v, 20, 20, s) - 0.5) * 2; return smooth(0.3, 3.4, e) + (fbm(u, v, 12, 12, s + 1, 4, 0.6) - 0.5) * 0.6; });
  return relief(g, 1.6, (u, v, x, y, h) => { const [id, a, b, W, HH] = at(x, y), e = Math.min(a, W - 1 - a, b, HH - 1 - b); let q = e < 1 ? hex(0x4b463c) : mul(mix(hex(0x857c6d), hex(0xb6ac9a), hash(id, 1, s)), 0.88 + hash(x, y, s + 3) * 0.16 + (h - 1) * 0.1); return moss(q, u, v, x, y, e < 2 ? 0.12 : -0.04, s + 9); });
}
const checker = s => { const g = H((u, v, x, y) => (fbm(u, v, 6, 6, s, 4) - 0.5) * 0.25 - (x % 32 < 1 || y % 32 < 1 ? 0.6 : 0)); return relief(g, 1, (u, v, x, y, h) => { const d = (Math.floor(x / 32) + Math.floor(y / 32)) % 2, vein = smooth(0.04, 0, Math.abs(fbm(u, v, 5, 5, s + 4 + d, 4, 0.6) - 0.5)); let c = d ? mix(hex(0x2e2f34), hex(0x6a6c74), vein * 0.6) : mix(hex(0xd9d4c8), hex(0x9d988f), vein * 0.6); return x % 32 < 1 || y % 32 < 1 ? mul(c, 0.6) : c; }); };
function carved(s) {   // a knot carved into a stone block
  const k = (x, y) => { const a = Math.abs(x % n - 31.5), b = Math.abs(y % n - 31.5), m = Math.max(a, b), d = a + b, r = Math.hypot(a, b); if (m > 29) return 1; if (m > 25) return 0.25; if (Math.abs(r - 17) < 3.2) return 1; if (Math.abs(d - 24) < 3 || Math.abs(a - b) < 2.6 && r > 6) return 0.85; if (r < 5) return 1; return 0.25; };
  const g = H((u, v, x, y) => k(x, y) * 1.1 + (fbm(u, v, 14, 14, s, 3, 0.6) - 0.5) * 0.4 - (m => m > 30.5 ? 0.6 : 0)(Math.max(Math.abs(x % n - 31.5), Math.abs(y % n - 31.5))));
  return relief(g, 1.5, (u, v, x, y, h) => mul(mix(hex(0x7d7466), hex(0xbdb29e), clamp(h * 0.8)), 0.9 + hash(x, y, s + 3) * 0.12));
}
const terracotta = s => { const g = H((u, v, x, y) => { const e = Math.min(x % 32, 31 - x % 32, y % 32, 31 - y % 32); return smooth(0, 2.5, e) + (fbm(u, v, 10, 10, s, 4) - 0.5) * 0.35; }); return relief(g, 1.4, (u, v, x, y, h) => { const e = Math.min(x % 32, 31 - x % 32, y % 32, 31 - y % 32), t = hash(Math.floor(x / 32), Math.floor(y / 32), s); return e < 1 ? hex(0x6d5a48) : mul(mix(hex(0x9c4f32), hex(0xc97a52), t * 0.6 + h * 0.3), 0.92 + hash(x, y, s + 2) * 0.12); }); };
// ---- roofs: rows of shingles, each row shading the one below (v up = up the roof, so rows overlap downward) --------------
function shingles(a, b, s, sw, sh, o = {}) {
  const at = (x, y) => { const r = Math.floor(y / sh), X = mod(x + (r % 2) * sw / 2, w), i = Math.floor(X / sw); return { r, id: r * 37 + i, a: X - i * sw, b: y % sh }; };
  const cut = p => sh - 1 - Math.floor(hash(p.id, 5, s) * (o.ragged === undefined ? 3 : o.ragged)) - (o.round ? Math.max(0, Math.abs(p.a - sw / 2 + 0.5) - sw * 0.22) ** 2 * 0.12 : 0);
  const g = H((u, v, x, y) => { const p = at(x, y), under = p.b > cut(p); return (under ? -0.5 : p.b / sh * 0.9) + (o.stone ? fbm(u, v, 14, 14, s + 1, 4, 0.6) * 0.5 : noise(u, v, 64, 5, s + 1) * 0.45) - (p.a < 1 ? 0.5 : 0) + (o.round && !under ? Math.sin(p.a / sw * Math.PI) * 0.5 : 0) + hash(x, y, s + 7) * 0.05; });
  return relief(g, 1.5, (u, v, x, y, h) => { const p = at(x, y), under = p.b > cut(p); let c = mul(mix(hex(a), hex(b), clamp(hash(p.id, 6, s) * 0.8 + (h - 0.5) * 0.4)), 0.72 + p.b / sh * 0.42); if (under) c = mul(hex(a), 0.42); if (p.b < 3 && !under) c = mul(c, 0.66 + p.b * 0.1); if (p.a < 1) c = mul(c, 0.5); return o.moss ? moss(c, u, v, x, y, p.b > sh * 0.55 ? 0.15 : 0.05, s + 20) : c; });
}
function thatch(s) {
  const g = H((u, v, x, y) => { const row = Math.floor((y + noise(u, 0.5, 12, 2, s) * 9) / 32), b = mod(y + noise(u, 0.5, 12, 2, s) * 9, 32); return noise(u + 0.01 * Math.sin(v * 25), v, 64, 4, s + 1) * 0.9 + noise(u, v, 40, 7, s + 2) * 0.4 + (b > 28 ? -0.6 : b / 32 * 0.4); });
  return relief(g, 1.9, (u, v, x, y, h) => { const b = mod(y + noise(u, 0.5, 12, 2, s) * 9, 32); let c = mix(hex(0x7b6030), hex(0xd3b468), clamp(h * 0.75)); if (hash(x, Math.floor(y / 7), s + 5) > 0.93) c = mix(c, hex(0x8c8a5a), 0.6); return b > 28 ? mul(c, 0.5) : b < 4 ? mul(c, 0.72) : c; });
}
// ---- cloth and pictures -------------------------------------------------------------------------------------------------
const cloth = (a, b, s) => { const g = H((u, v, x, y) => ((x + y) % 4 < 2 ? 0.25 : 0) + noise(u, v, 8, 3, s) * 0.5 + hash(x, y, s + 1) * 0.12); return relief(g, 0.9, (u, v, x, y, h) => mix(hex(a), hex(b), clamp(h * 0.9))); };
const quads = f => S((u, v, x, y) => f(Math.floor(x / n) + 2 * Math.floor(y / n), x % n, y % n, x, y));   // 0 upper left, 1 upper right, 2 lower left, 3 lower right
const tints = [[0x8e2420, 0xc4453a, 0xe9d8b4], [0x23406e, 0x4a74ae, 0xe4dcc2], [0x2f5a34, 0x5d8f55, 0xeadfb9], [0xb9a884, 0xe8dcc0, 0x9a5a3c]];
const weave = (c, x, y, s = 1) => mul(c, 0.86 + ((x + y) % 4 < 2 ? 0.1 : 0) + hash(x, y, s) * 0.12);
const quilt = () => quads((q, a, b, x, y) => { const [d, l, t] = tints[q].map(hex), i = Math.floor(a / 16), j = Math.floor(b / 16), p = a % 16, r = b % 16, dm = Math.abs(p - 7.5) + Math.abs(r - 7.5); let c = (i + j) % 2 ? d : l; if (dm < 4.5) c = t; if (p < 1 || r < 1) c = mul(c, 0.6); else if ((p === 2 || r === 2) && (a + b) % 4 < 2) c = mix(c, t, 0.45); return weave(mul(c, 0.92 + 0.14 * Math.sin(p / 15 * 3.14) * Math.sin(r / 15 * 3.14)), x, y); });
const rugs = () => quads((q, a, b, x, y) => {
  if (q === 3) { const f = noise((x + 0.5) / w, (y + 0.5) / w, 40, 14, 80) * 0.6 + noise((x + 0.5) / w, (y + 0.5) / w, 64, 30, 81) * 0.5; return mul(mix(hex(0x3a2417), hex(0x82573a), clamp(f)), 0.95 + hash(x, y, 82) * 0.12); }
  const [d, l, t] = tints[q].map(hex), e = Math.min(a, 63 - a, b, 63 - b), dm = Math.abs(a - 31.5) + Math.abs(b - 31.5); let c = d;
  if (b < 3 || b > 60) return (a % 4 < 2) ? weave(t, x, y) : mul(t, 0.6); if (e < 6) c = t; else if (e < 8) c = mul(d, 0.7); else if (e < 13) c = (Math.floor((a + b) / 5) % 2) ? l : t; else if (e < 15) c = mul(d, 0.7);
  else if (dm < 8) c = t; else if (dm < 12) c = d; else if (dm < 18) c = l; else if (dm < 20) c = t; else { const A = a % 12 - 6, B = b % 12 - 6; if (Math.abs(A) + Math.abs(B) < 3) c = l; } return weave(c, x, y);
});
// little oil paintings, 64 x 64, drawn as shapes on a canvas
function canvas(draw) { return quads((q, a, b, x, y) => { const u = a / 63, v = b / 63; let c = draw(q, u, v, a, b); return mul(c, 0.9 + noise((x + 0.5) / w, (y + 0.5) / w, 50, 30, 90) * 0.2 + ((a + b) % 3 === 0 ? 0.03 : 0)); }); }
const C = h => hex(h), hill = (u, k, p, s) => Math.sin(u * k + p) * s, inC = (u, v, x, y, r) => Math.hypot(u - x, v - y) < r;
const artA = () => canvas((q, u, v) => {
  if (q === 0) { // sunset over the lake
    let c = mix(C(0x3a4a78), C(0xf4a45c), clamp(v * 1.9)); if (inC(u, v, 0.62, 0.44, 0.1)) c = C(0xffe7a0); if (v > 0.38 + hill(u, 9, 1, 0.05) + u * 0.06 && v < 0.56) c = C(0x3c3552); if (v >= 0.55) { c = mix(C(0xd98a55), C(0x26345a), (v - 0.55) * 2.2); if (Math.abs(u - 0.62) < 0.1 && Math.sin(v * 90) > 0) c = C(0xffdf9a); } if (u < 0.16 + Math.sin(v * 40) * 0.03 && v > 0.12 + u) c = C(0x1e2b22); return c; }
  if (q === 1) { // a goblin, very pleased with himself
    let c = mix(C(0x5a3b2c), C(0x2e1f1c), Math.hypot(u - 0.5, v - 0.45)); if (v > 0.78 - 0.1 * Math.cos((u - 0.5) * 5)) c = C(0x7a2a2a); if (Math.abs(u - 0.5) > 0.2 && Math.abs(u - 0.5) < 0.44 && Math.abs(v - 0.42 - Math.abs(u - 0.5) * 0.12 + 0.04) < 0.09 * (0.46 - Math.abs(u - 0.5)) * 6) c = C(0x5c8a3a); if (Math.hypot((u - 0.5) * 1.15, v - 0.45) < 0.27) c = mix(C(0x86b44e), C(0x557d34), v); if (inC(u, v, 0.4, 0.4, 0.05) || inC(u, v, 0.6, 0.4, 0.05)) c = C(0xf4e05a); if (inC(u, v, 0.41, 0.41, 0.02) || inC(u, v, 0.59, 0.41, 0.02)) c = C(0x1a1a12); if (inC(u, v, 0.5, 0.5, 0.045)) c = C(0x4c7030); if (Math.abs(v - 0.6 + (u - 0.5) ** 2 * 1.6) < 0.018 && Math.abs(u - 0.5) < 0.13) c = C(0x2b1a12); if (Math.abs(u - 0.44) < 0.013 && v > 0.57 && v < 0.62) c = C(0xf5efd8); if (v < 0.21 && v > 0.09 && Math.abs(u - 0.5) < 0.2 && (v > 0.15 || Math.sin(u * 47) > 0)) c = C(0xe2b93c); return c; }
  if (q === 2) { // a cottage in the hills
    let c = mix(C(0x7fb2d8), C(0xe2edd8), v * 1.6); if (inC(u, v, 0.2, 0.2, 0.07) || inC(u, v, 0.27, 0.22, 0.06)) c = C(0xf7f6ee); if (v > 0.5 + hill(u, 5, 0.5, 0.08)) c = C(0x7ea257); if (v > 0.66 + hill(u, 4, 3, 0.05)) c = C(0x587f3c); if (u > 0.4 && u < 0.72 && v > 0.5 && v < 0.74) c = C(0xe8d9b0); if (v < 0.52 && v > 0.32 && Math.abs(u - 0.56) < (v - 0.3) * 0.95) c = C(0xa0482f); if (u > 0.52 && u < 0.6 && v > 0.6 && v < 0.74) c = C(0x5a3a24); if (u > 0.43 && u < 0.49 && v > 0.56 && v < 0.62) c = C(0xffd977); if (u > 0.64 && u < 0.69 && v > 0.24 && v < 0.42) c = C(0x7a5c4c); if (v > 0.74 && Math.abs(u - 0.56 - (v - 0.74) * Math.sin(v * 9) * 0.6) < 0.05 + (v - 0.74) * 0.25) c = C(0xc9ad7c); return c; }
  let c = mix(C(0x20303a), C(0x3c5560), v); const d = Math.hypot((u - 0.52) * 0.8, (v - 0.45) * 1.7); if (d < 0.23) c = mix(C(0xd8a040), C(0xf0d890), clamp(0.6 - (v - 0.4) * 3)); if (u < 0.3 && u > 0.12 && Math.abs(v - 0.45) < (0.32 - u) * 0.9) c = C(0xb86a2a); if (inC(u, v, 0.7, 0.42, 0.028)) c = C(0x101010); if (d < 0.23 && Math.sin(u * 60) * Math.sin(v * 60) > 0.75) c = C(0xb8792c); if (v > 0.8) c = C(0x6b4a2e); return c; // the one that got away
});
const artB = () => canvas((q, u, v) => {
  if (q === 0) { let c = mix(C(0x3a2c26), C(0x5b463a), v); if (v > 0.72) c = C(0x7a5434); if (Math.abs(u - 0.5) < 0.13 + 0.06 * Math.sin((v - 0.5) * 9) && v > 0.52 && v < 0.82) c = mix(C(0x4c78a0), C(0x27456a), u); for (const [x, y, k] of [[0.35, 0.3, 0xe8e2d0], [0.52, 0.22, 0xe0b23a], [0.66, 0.32, 0xc04038], [0.45, 0.42, 0xd86a9a], [0.6, 0.45, 0xf0f0e8]]) { const r = Math.hypot(u - x, v - y), a = Math.atan2(v - y, u - x); if (r < 0.075 + 0.025 * Math.cos(a * 6)) c = C(k); if (r < 0.025) c = C(0xe8b030); } if (v > 0.4 && v < 0.56 && Math.abs(Math.sin(u * 40)) > 0.85 && Math.abs(u - 0.5) < 0.15) c = C(0x4f7a38); return c; } // flowers
  if (q === 1) { let c = mix(C(0x0b1026), C(0x223262), v); if (hash(Math.floor(u * 40), Math.floor(v * 40), 7) > 0.965) c = C(0xf4f0d8); if (inC(u, v, 0.3, 0.27, 0.15)) c = C(0xe9e6d6); if (inC(u, v, 0.26, 0.24, 0.03) || inC(u, v, 0.35, 0.31, 0.035)) c = C(0xc3beae); if (v > 0.2 && v < 0.64 && Math.abs(u - 0.68) < 0.07 * Math.min(1, (v - 0.18) * 5)) c = v < 0.32 ? C(0xc8402e) : C(0xe8e8ec); if (inC(u, v, 0.68, 0.42, 0.03)) c = C(0x4a90c0); if (v >= 0.64 && v < 0.84 && Math.abs(u - 0.68) < (0.86 - v) * 0.3) c = v < 0.74 ? C(0xfff0a0) : C(0xf08a2c); if (v > 0.86 + hill(u, 7, 0, 0.03)) c = C(0x77787c); return c; } // rocket
  if (q === 2) { let c = mix(C(0xb7c9c0), C(0xe6dfc4), v); if (v > 0.68) c = C(0x7e9450); const b = Math.hypot((u - 0.48) * 0.95, (v - 0.56) * 1.2); if (b < 0.22) c = mix(C(0xf7f3ea), C(0xc9bda6), v); if (inC(u, v, 0.68, 0.32, 0.1)) c = C(0xf4efe4); if (u > 0.76 && u < 0.86 && Math.abs(v - 0.33) < (0.86 - u) * 0.4) c = C(0xe89a2c); if (inC(u, v, 0.7, 0.21, 0.045) || inC(u, v, 0.65, 0.22, 0.04)) c = C(0xc8322c); if (inC(u, v, 0.71, 0.3, 0.017)) c = C(0x121212); if (v > 0.74 && v < 0.88 && (Math.abs(u - 0.43) < 0.012 || Math.abs(u - 0.53) < 0.012)) c = C(0xd88a2a); return c; } // chicken
  const s = [0xc8b48a, 0x7d3a2e, 0x2f4a5c, 0xd9a441, 0x39352f]; const r = Math.hypot(u - 0.42, v - 0.4); let c = C(s[0]); if (r < 0.28) c = C(s[2]); if (r < 0.18) c = C(s[3]); if (u + v > 1.15 && u + v < 1.35) c = C(s[1]); if (Math.abs(u - 0.75) < 0.03 || Math.abs(v - 0.78) < 0.02) c = C(s[4]); if (u > 0.6 && v > 0.55 && u < 0.7 && v < 0.72) c = C(s[3]); return c; // modern art
});
const dials = () => quads((q, a, b, x, y) => { const X = a - 31.5, Y = b - 31.5, r = Math.hypot(X, Y), an = Math.atan2(X, -Y);
  if (q === 0) { let c = mix(hex(0xf0e6cc), hex(0xd8c9a2), r / 32); const h = mod(an / 6.2832 * 12 + 0.5, 1) - 0.5, m = mod(an / 6.2832 * 60 + 0.5, 1) - 0.5, big = Math.round(mod(an / 6.2832 * 12, 12)) % 3 === 0; if (r > 21 && r < 27 && Math.abs(h) * r * 0.52 < (big ? 1.8 : 1)) c = hex(0x2c2018); if (r > 27.5 && r < 29 && Math.abs(m) < 0.25) c = hex(0x54402e); if (Math.abs(r - 30) < 0.8) c = hex(0x6b4a24); if (r < 2) c = hex(0x2c2018); return c; }
  if (q === 1) { if (r > 30.5) return hex(0x17130f); const k = mod(Math.floor(an / 6.2832 * 20 + 0.5), 20), odd = k % 2; let c = odd ? hex(0xe6d8b4) : hex(0x1d1b19); if (Math.abs(r - 25) < 1.6 || Math.abs(r - 15) < 1.6) c = odd ? hex(0x2f7a45) : hex(0xb3302a); if (r > 27) c = hash(k, 1, 4) > 0.2 && Math.abs(mod(an / 6.2832 * 20 + 0.5, 1) - 0.5) < 0.2 && r < 29.6 ? hex(0xe8e4d8) : hex(0x17130f); if (r < 4.2) c = hex(0x2f7a45); if (r < 2) c = hex(0xb3302a); return mul(c, 0.9 + hash(x, y, 5) * 0.16); }
  const s = q === 2 ? 60 : 61, shelf = b < 32 ? 0 : 1, B = b % 32; let i = 0, X0 = 0, W = 0; const r0 = rng(s * 7 + shelf); while (X0 + W <= a) { X0 += W; W = 5 + Math.floor(r0() * 5); i++; } W = Math.min(W, 64 - X0); const hh = 20 + Math.floor(hash(i, shelf, s) * 9), kinds = [0x7d2b26, 0x2f4b78, 0x3b6340, 0xa9803a, 0x5a3b62, 0x8a5a35, 0x2f3a3e, 0xb7a988]; if (31 - B > hh) return mul(hex(0x1f1610), 0.8 + hash(x, y, 1) * 0.3); let c = hex(kinds[Math.floor(hash(i, shelf + 3, s) * 8)]); const e = Math.min(a - X0, X0 + W - 1 - a); c = mul(c, e < 1 ? 0.55 : e < 2 ? 0.95 : 1.12); const t = 31 - B; if (t === hh - 4 || t === 5 || (t === hh - 6 && i % 2)) c = mix(c, hex(0xe2c46a), 0.8); return mul(c, 0.92 + hash(x, y, 2) * 0.14); });
// 5 x 7 letters for the door mats
const font = { A: '01110100011000111111100011000110001', B: '11110100011111010001100011000111110', E: '11111100001000011110100001000011111', G: '01110100011000010111100011000101110', H: '10001100011000111111100011000110001', I: '01110001000010000100001000010001110', L: '10000100001000010000100001000011111', M: '10001110111010110101100011000110001', N: '10001110011010110011100011000110001', O: '01110100011000110001100011000101110', S: '01111100001000001110000010000111110', T: '11111001000010000100001000010000100', W: '10001100011000110101101011101110001', Y: '10001100010101000100001000010000100', C: '01110100011000010000100001000101110', W2: '', '!': '00100001000010000100001000000000100' };
const lines = [['WELCOME'], ['GO AWAY'], ['NO', 'GOBLINS'], ['HOME!']];
const mats = () => quads((q, a, b, x, y) => { let c = mix(hex(0x8a6a3c), hex(0xb8935a), noise((x + 0.5) / w, (y + 0.5) / w, 60, 40, 70)); const e = Math.min(a, 63 - a, b - 12, 51 - b); if (b < 12 || b > 51) return mul(c, 0.8); if (e < 3) return mul(hex(q === 1 ? 0x6b2420 : 0x33502f), 0.9 + hash(x, y, 1) * 0.2); lines[q].forEach((t, k) => { const X = a - Math.floor((64 - t.length * 8 + 2) / 2), Y = b - (lines[q].length > 1 ? 20 + k * 13 : 27), i = Math.floor(X / 8), p = mod(X, 8); if (X >= 0 && i < t.length && t[i] !== ' ' && Y >= 0 && Y < 10 && p < 6) { const L = font[t[i]]; if (L[Math.min(6, Math.floor(Y * 0.7)) * 5 + Math.min(4, Math.floor(p * 5 / 6))] === '1') c = hex(0x231a12); } }); return mul(c, 0.88 + hash(x, y, 3) * 0.22); });
function leaves(s) { const o = S((u, v, x, y) => mul(hex(0x1c2b14), 0.7 + hash(x, y, s) * 0.5)), r = rng(s + 1); for (let i = 0; i < 640; i++) { const x = r() * w, y = r() * w, a = r() * 6.283, L = 4 + r() * 3, c = mul(mix(hex(0x3f6a2c), hex(0x86ad4c), r()), 0.6 + i / 640 * 0.55); for (let j = -8; j <= 8; j++) for (let q = -8; q <= 8; q++) { const p = q * Math.cos(a) + j * Math.sin(a), z = j * Math.cos(a) - q * Math.sin(a), e = Math.hypot(p / L, z / (L * 0.72 * (1 - p / L * 0.45))); if (e < 1) o.set(Math.round(x + q), Math.round(y + j), mul(c, Math.abs(z) < 0.5 ? 1.3 : e > 0.8 ? 0.75 : 1)); } } return o; }
const straw = s => { const g = H((u, v, x, y) => Math.sin((y % 16) / 16 * Math.PI) + noise(u, v, 40, 10, s) * 0.4 + (mod(x + Math.floor(y / 16) * 9 + (y % 16), 16) < 2 ? -0.5 : 0)); return relief(g, 1.5, (u, v, x, y, h) => mul(mix(hex(0x7a5a26), hex(0xdcb765), clamp(h * 0.75)), 0.9 + hash(x, y, s + 1) * 0.14)); };
const hay = s => { const g = H((u, v, x, y) => noise(u, v, 10, 60, s) * 0.8 + noise(u, v, 24, 40, s + 1) * 0.5 + hash(x, y, s + 2) * 0.1); return relief(g, 2, (u, v, x, y, h) => { const q = x % n; if ((q > 14 && q < 19) || (q > 45 && q < 50)) return mul(mix(hex(0x6a4a24), hex(0x9a7340), (x + y) % 5 / 5), 0.9); return mix(hex(0x8f6f2a), hex(0xe6c767), clamp(h * 0.75)); }); };
const metal = (a, b, s) => { const g = H((u, v, x, y) => fbm(u, v, 14, 14, s, 4, 0.6) * 0.9); return relief(g, 1.4, (u, v, x, y, h) => mix(hex(a), hex(b), clamp(h * 0.9))); };
// flat colours for small coloured parts, 8 x 8 squares of 16 px, read left to right from the top
const swatch = [0x2a2a2e, 0x55585e, 0x9a9da2, 0xe9e6dc, 0xc9a13a, 0xf3d77a, 0xb3302a, 0x7d1f1c, 0x2f4b78, 0x5f8fc6, 0x3b6340, 0x7fae58, 0xf2c230, 0xe8862a, 0xb35a2c, 0x6b3c22,
  0x4a2f1e, 0x8a6236, 0xc09a62, 0xe7cfa0, 0xf7f1df, 0x111012, 0x5d8a3c, 0x7fae4e, 0x3d5f2a, 0xf4e35a, 0xd98a9a, 0xf0c4c8, 0x8a4a78, 0xc7d8e0, 0x4f7f8f, 0x88b9c4,
  0x6e7f84, 0xaebfc0, 0xd8a24a, 0x9c6a2c, 0xff9a2e, 0xffd45a, 0xfff3b0, 0xd8421e, 0x3a3330, 0x6a5c50, 0xa08f7a, 0xd7c8ae, 0x5a7a30, 0x9cc060, 0x2d4a24, 0xc7dd8a,
  0xb8c6cc, 0x74858c, 0x46555c, 0x26323a, 0xe06a7a, 0xf29ab0, 0xffffff, 0xcfe8f4, 0x57301c, 0x3a2012, 0x24140c, 0x7b4a2c, 0xa8c8a0, 0x587858, 0xe0b080, 0xb07850];
const swatches = () => S((u, v, x, y) => mul(hex(swatch[Math.floor(y / 16) * 8 + Math.floor(x / 16)]), 0.93 + hash(x >> 1, y >> 1, 3) * 0.12));
const glass = () => { const s = S((u, v, x, y) => mix(hex(0x9fc4cc), hex(0xe2f2f4), smooth(0.35, 0.75, noise(u, v, 4, 4, 5) * 0.6 + 0.4 * (Math.abs(mod(x + y, n) - 20) < 5 ? 1 : 0)))); s.alpha = 0.5; return s; };

const all = [];
const add = (name, f, lift = 0.9) => all.push([name, f, lift]);
for (const k of ['pine', 'rubber', 'dark']) add(k + 'Planks', () => planks(k, 100 + k.length * 20), 0.88);
for (const k of Object.keys(woods)) add(k + 'Panel', () => panel(k, 200 + k.length * 20), 0.88);
for (const k of Object.keys(woods)) add(k + 'Beam', () => beam(k, 300 + k.length * 20), 0.86);
for (const k of Object.keys(woods)) add(k + 'Floor', () => floor(k, 400 + k.length * 20), 0.88);
add('beamEnds', beamEnds, 0.86);
add('plasterWhite', () => plaster(0xc9beab, 0xefe8d8, 500), 1); add('plasterOchre', () => plaster(0xb98f56, 0xe0bd84, 510), 1); add('plasterRose', () => plaster(0xa8685a, 0xd49a86, 520), 1);
add('cobble', () => cobble(0x7a7060, 0xb9ad97, 0x4a4338, 530)); add('mossyCobble', () => cobble(0x7a7060, 0xaea38d, 0x4a4338, 530, true));
add('stoneBricks', () => bricks(0x857a68, 0xbcb09a, 0x514a3e, 540, 32, 16)); add('mossyBricks', () => bricks(0x857a68, 0xb2a791, 0x514a3e, 540, 32, 16, { moss: 1 }));
add('polished', () => polished(0x9a8f7c, 0xc4b9a3, 550)); add('darkBricks', () => bricks(0x55575b, 0x85888c, 0x333438, 560, 32, 16)); add('darkCobble', () => cobble(0x55575b, 0x8b8e92, 0x323338, 565)); add('darkPolished', () => polished(0x63666b, 0x8d9095, 568));
add('redBricks', () => bricks(0x7e3424, 0xb8603f, 0x9a8c78, 570, 32, 16 / 2 * 1.0 === 8 ? 16 : 16, { burnt: 1 })); add('whiteBricks', () => bricks(0x9a8a78, 0xcabca6, 0x8c8272, 580, 32, 16, { wash: 1 }));
add('paving', () => paving(590)); add('checker', () => checker(600)); add('carved', () => carved(610)); add('terracotta', () => terracotta(620));
add('shingle', () => shingles(0x6a4a2e, 0xa67c50, 630, 16, 16)); add('darkShingle', () => shingles(0x33261e, 0x66503f, 640, 16, 16)); add('mossyShingle', () => shingles(0x55452f, 0x8a7350, 630, 16, 16, { moss: 1 }));
add('thatch', () => thatch(650)); add('clayTile', () => shingles(0x93402a, 0xcf7450, 660, 16, 16, { round: 1, ragged: 1, stone: 1 })); add('slate', () => shingles(0x454b55, 0x7d8692, 670, 16, 16, { stone: 1, ragged: 2 }));
add('clothRed', () => cloth(0x7e201d, 0xc4453a, 680)); add('clothBlue', () => cloth(0x22406e, 0x4f7ab4, 682)); add('clothGreen', () => cloth(0x2c5531, 0x639258, 684)); add('clothCream', () => cloth(0xb8a987, 0xf0e6cd, 686));
add('quilt', quilt, 1); add('rugs', rugs, 0.95); add('artA', artA, 1); add('artB', artB, 1); add('dials', dials, 1); add('mats', mats, 0.95);
add('ivy', () => leaves(700)); add('straw', () => straw(710)); add('hay', () => hay(720)); add('iron', () => metal(0x232427, 0x5c5f66, 730)); add('brass', () => metal(0x7a5518, 0xdcb14a, 740)); add('potClay', () => metal(0x8c4a2e, 0xc9805a, 750));
add('swatches', swatches, 1); add('glass', glass, 1); add('fur', () => S((u, v, x, y) => mul(mix(hex(0x3a2417), hex(0x82573a), clamp(noise(u, v, 40, 14, 80) * 0.6 + noise(u, v, 64, 30, 81) * 0.5)), 0.95 + hash(x, y, 82) * 0.12)));

// the factory and the laboratory
// smooth concrete: big poured slabs with form-tie holes
add('concrete', () => { const g = H((u, v, x, y) => (fbm(u, v, 7, 7, 900, 4, 0.6) - 0.5) * 0.7 + (hash(x, y, 901) - 0.5) * 0.12 - (x % n < 1 || y % n < 1 ? 0.7 : 0) - (Math.hypot(x % n - 9, y % n - 9) < 2.4 || Math.hypot(x % n - 54, y % n - 54) < 2.4 ? 0.8 : 0)); return relief(g, 1.2, (u, v, x, y, h) => mul(mix(hex(0x85878a), hex(0xb4b6b7), clamp(0.5 + h * 0.6 + (noise(u, v, 4, 4, 903) - 0.5) * 0.5)), 0.96 + hash(x, y, 902) * 0.08)); });
// hazard floor: worn yellow and black diagonals on concrete
add('hazard', () => { const g = H((u, v, x, y) => (fbm(u, v, 14, 14, 910, 4, 0.6) - 0.5) * 0.5 - (x % n < 1 || y % n < 1 ? 0.6 : 0)); return relief(g, 1.2, (u, v, x, y, h) => { const stripe = mod(x + y, 32) < 16, wear = smooth(0.6, 0.8, fbm(u, v, 9, 9, 911, 4, 0.6)); let c = stripe ? hex(0xd9a91e) : hex(0x26262a); c = mix(c, hex(0x8c8d8f), wear * 0.6); return mul(c, 0.9 + hash(x, y, 912) * 0.14 + h * 0.1); }); });
// laboratory tiles: white, four to a block, thin grey joints and a soft shine
add('labTiles', () => { const g = H((u, v, x, y) => { const e = Math.min(x % 32, 31 - x % 32, y % 32, 31 - y % 32); return smooth(0, 1.8, e) * 0.8 + (noise(u, v, 6, 6, 920) - 0.5) * 0.12; }); return relief(g, 1, (u, v, x, y, h) => { const e = Math.min(x % 32, 31 - x % 32, y % 32, 31 - y % 32), shine = smooth(0.1, 0, Math.abs(mod(x + y, 32) / 32 - 0.7)) * 0.05; return e < 1 ? hex(0x98a0a4) : mul(mix(hex(0xd4dbdc), hex(0xf2f5f4), clamp(noise(u, v, 3, 3, 921) + shine * 4)), 0.98 + hash(x, y, 922) * 0.04); }); }, 1);
// riveted steel plates
add('steelPlating', () => { const rivet = (x, y) => { const a = x % n, b = y % 32; return Math.min(Math.hypot(a - 5, b - 5), Math.hypot(a - n + 6, b - 5), Math.hypot(a - 5, b - 26), Math.hypot(a - n + 6, b - 26)); }; const g = H((u, v, x, y) => (noise(u, v, 40, 4, 930) - 0.5) * 0.3 + (fbm(u, v, 12, 12, 931, 3, 0.6) - 0.5) * 0.25 - (y % 32 < 1 || x % n < 1 ? 0.8 : 0) + smooth(3, 1, rivet(x, y)) * 0.9); return relief(g, 1.5, (u, v, x, y, h) => mul(mix(hex(0x59646b), hex(0x9aa6ac), clamp(0.45 + h * 0.5 + (noise(u, v, 4, 12, 932) - 0.5) * 0.4)), 0.95 + hash(x, y, 933) * 0.1)); });
// steel grating: bars over the dark
add('grate', () => { const g = H((u, v, x, y) => { const bar = x % 16 < 4 || y % 8 < 3; return (bar ? 0.9 : -0.3) + (fbm(u, v, 16, 16, 940, 3, 0.6) - 0.5) * 0.3; }); return relief(g, 1.3, (u, v, x, y, h) => { const bar = x % 16 < 4 || y % 8 < 3; return mul(bar ? mix(hex(0x565d63), hex(0x8f989e), clamp(h * 0.7 + (x % 16 < 4 ? 0.2 : 0))) : hex(0x17191c), 0.94 + hash(x, y, 941) * 0.12); }); });
// a tank of green specimen liquid behind glass: bubbles and glints
add('tank', () => S((u, v, x, y) => { let q = mix(hex(0x1c5a3a), hex(0x5cc47e), clamp(noise(u, v, 3, 5, 952) * 0.7 + noise(u, v, 8, 3, 953) * 0.3)); for (let i = 0; i < 26; i++) { const bx = hash(i, 1, 950) * w, by = hash(i, 2, 950) * w, r = 1.5 + hash(i, 3, 950) * hash(i, 4, 950) * 6, dx = mod(x - bx + n, w) - n, dy = mod(y - by + n, w) - n, d = Math.hypot(dx, dy); if (d < r) q = mix(q, hex(0xe2ffee), d > r - 1.4 ? 0.75 : Math.hypot(dx + r * 0.35, dy - r * 0.35) < r * 0.3 ? 0.9 : 0.18); } if (Math.abs(mod(x, n) - 10) < 3) q = mix(q, hex(0xf0fff6), 0.3); return mul(q, 0.95 + hash(x, y, 954) * 0.1); }), 1);

// the goblin huts
// mud smeared by hand over woven sticks: straw in it, cracks, and places where it has fallen off
add('mudWall', () => {
  const gone = (u, v) => smooth(0.69, 0.71, fbm(u, v, 3, 3, 964, 4, 0.55) + (noise(u, v, 20, 20, 965) - 0.5) * 0.09), crack = (u, v) => worley(u + 0.03 * noise(u, v, 7, 7, 966), v + 0.03 * noise(u, v, 7, 7, 967), 5, 5, 968, 0.9).edge;
  const stick = (x, y) => { const up = x % 32, over = (Math.floor(x / 32) + Math.floor(y / 10)) % 2 === 0, r = Math.sin(((y % 10) + 0.5) / 10 * Math.PI), s = up > 12 && up < 19 ? Math.sin((up - 12) / 7 * Math.PI) : 0; return s > 0 && !over ? { h: 0.2 + s * 0.5, id: 90 + Math.floor(x / 32) } : { h: r * 0.6, id: Math.floor(y / 10) }; };
  const straws = []; { const r = rng(969); for (let i = 0; i < 85; i++) straws.push([r() * w, r() * w, (r() - 0.5) * 2.4, 4 + r() * 9]); }
  const straw = new Float32Array(w * w); for (const [x, y, a, l] of straws) for (let i = 0; i < l; i += 0.5) straw[Math.floor(mod(y + Math.sin(a) * i, w)) * w + Math.floor(mod(x + Math.cos(a) * i, w))] = 1;
  const g = H((u, v, x, y) => { const q = gone(u, v); return lerp(1.1 + fbm(u, v, 5, 5, 960, 4, 0.6) * 0.9 + noise(u + 0.1 * noise(u, v, 3, 3, 963), v, 5, 26, 961) * 0.45 - smooth(0.05, 0.0, crack(u, v)) * 0.4 * smooth(0.55, 0.7, noise(u, v, 4, 4, 970)) + straw[y * w + x] * 0.12, stick(x, y).h, q); });
  return relief(g, 1.7, (u, v, x, y, h) => { if (gone(u, v) > 0.5) { const s = stick(x, y); return mul(mix(hex(0x3a2818), hex(0x8a6a44), clamp(s.h * 1.2)), 0.75 + hash(s.id, 3, 971) * 0.35); }
    let c = mix(mix(hex(0x6b4e34), hex(0xb08a60), clamp(h * 0.75 - 0.75)), hex(0x7d6a50), smooth(0.5, 0.75, fbm(u, v, 3, 3, 972, 3)) * 0.5); if (straw[y * w + x]) c = mix(c, hex(0xd0b06c), 0.55); return mul(c, 0.93 + hash(x, y, 973) * 0.1); });
}, 0.92);
// old boards of all widths, nailed up badly
add('crookedBoards', () => {
  const cuts = [0, 17, 30, 49, 64, 77, 97, 111, 128], wave = (i, x) => 1.7 * Math.sin((x / w + hash(i % 8, 1, 980)) * Math.PI * 2) + 0.6 * Math.sin((x / w * 2 + hash(i % 8, 2, 980)) * Math.PI * 2);
  const at = (x, y) => { for (let i = 0; i < 9; i++) { const lo = cuts[i % 8] + (i === 8 ? w : 0) + wave(i, x), hi = cuts[i % 8 + 1] + (i === 8 ? w : 0) + wave(i + 1, x); if (y >= lo && y < hi) return { i: i % 8, a: y - lo, b: hi - lo }; } return { i: 7, a: y + w - cuts[7] - wave(7, x), b: 17 }; };
  const joint = i => Math.floor(hash(i, 4, 981) * w), side = (i, x) => mod(x - joint(i), w);
  const g = H((u, v, x, y) => { const p = at(x, y), e = Math.min(p.a, p.b - p.a), j = side(p.i, x), nail = Math.min(Math.hypot(j - 5, p.a - p.b * 0.3), Math.hypot(j - 5, p.a - p.b * 0.7), Math.hypot(j - w + 5, p.a - p.b * 0.5)); return grain(u, v + p.i * 0.13, 982 + p.i, 56) * 0.9 + noise(u, v, 9, 9, 983) * 0.3 - smooth(2.4, 0.4, e) * 1.1 - (j < 1.5 ? 0.9 : 0) + smooth(2.2, 0.8, nail) * 0.4; });
  return relief(g, 1.8, (u, v, x, y, h) => { const p = at(x, y), e = Math.min(p.a, p.b - p.a), j = side(p.i, x), k = hash(p.i, 5, 984), nail = Math.min(Math.hypot(j - 5, p.a - p.b * 0.3), Math.hypot(j - 5, p.a - p.b * 0.7), Math.hypot(j - w + 5, p.a - p.b * 0.5)); if (e < 1.1 || j < 1.5) return hex(0x1b130d); let c = mix(mix(hex(0x4c3826), hex(0x9a7a52), clamp(h * 0.75)), hex(0x837a6a), 0.15 + k * 0.45); if (nail < 1.6) c = hex(0x34302e); else if (nail < 3 && p.a > p.b * 0.3) c = mul(c, 0.72); return mul(c, 0.78 + k * 0.38); });
}, 0.9);
// skins of all kinds sewn together with gut
add('hide', () => {
  const cell = (u, v) => worley(u + 0.09 * (noise(u, v, 4, 4, 990) - 0.5), v + 0.09 * (noise(u, v, 4, 4, 991) - 0.5), 2, 2, 992, 0.62), tone4 = [[0x5b3d27, 0x9a6c45], [0x7a5b3c, 0xbb9468], [0x473326, 0x7c5a40], [0x8b7355, 0xc7ac84], [0x6a4027, 0xa8683f]];
  const g = H((u, v, x, y) => { const c = cell(u, v); return (0.55 + 0.35 * smooth(0.0, 0.07, c.edge)) + fbm(u, v, 12, 9, 993, 4, 0.6) * 0.5 + noise(u, v, 64, 22, 994) * 0.35; });
  return relief(g, 1.5, (u, v, x, y, h) => { const c = cell(u, v), t = tone4[Math.floor(hash(c.id, 1, 995) * 5) % 5]; let q = mix(hex(t[0]), hex(t[1]), clamp((h - 0.75) * 1.1)); const spot = hash(c.id, 2, 995) > 0.62 ? smooth(0.6, 0.66, noise(u, v, 11, 11, 996)) : 0; q = mix(q, hex(0x2f2018), spot * 0.6); if (c.edge < 0.014) return mix(q, hex(0x2a1b12), 0.7); if (c.edge < 0.05 && (x * 2 + y * 3) % 17 < 4) return mul(hex(0xdcc9a0), 0.85 + hash(x, y, 997) * 0.2); return mul(q, 0.92 + hash(x, y, 998) * 0.13); });
}, 0.9);
// straw thrown on in heaps: long uneven strands, dark hollows, a little green
add('shaggyStraw', () => {
  const lean = (u, v) => 0.012 * Math.sin(v * 12.566 + 6 * noise(u, v, 4, 2, 1000)) + 0.02 * (noise(u, v, 5, 3, 1001) - 0.5), drop = (u, y) => mod(y + noise(u, 0.5, 18, 2, 1002) * 26 + noise(u, 0.5, 50, 2, 1003) * 10, 64);
  const g = H((u, v, x, y) => { const b = drop(u, y); return noise(mod(u + lean(u, v), 1), v, 60, 3, 1004) * 1.1 + noise(mod(u + lean(u, v), 1), v, 30, 5, 1005) * 0.5 + (b > 58 ? -0.8 : b / 64 * 0.6); });
  return relief(g, 2.1, (u, v, x, y, h) => { const b = drop(u, y); let c = mix(hex(0x5d4620), hex(0xd8b566), clamp(h * 0.62 - 0.08)); c = mix(c, hex(0x77803f), smooth(0.6, 0.75, fbm(u, v, 3, 3, 1006, 3)) * 0.4); if (hash(x, Math.floor(y / 9), 1007) > 0.95) c = mix(c, hex(0xf0d791), 0.7); return b > 58 ? mul(c, 0.42) : b < 5 ? mul(c, 0.7) : c; });
}, 0.88);

const rows = Math.ceil(all.length / ACROSS), W = ACROSS * w, px = new Uint8Array(W * rows * w * 4);
all.forEach(([name, make, lift], i) => {
  const s = make(), ox = i % ACROSS * w, oy = Math.floor(i / ACROSS) * w;
  for (let y = 0; y < w; y++) for (let x = 0; x < w; x++) { const c = s.get(x, y), o = ((oy + y) * W + ox + x) * 4; for (let k = 0; k < 3; k++) px[o + k] = Math.round(255 * Math.pow(clamp(c[k] / 255), lift)); px[o + 3] = Math.round(255 * (s.alpha || 1)); }
});
const file = png(W, rows * w, px, 4);
fs.mkdirSync(path.join(root, 'Resources/Home'), { recursive: true });
fs.writeFileSync(path.join(root, 'Resources/Home/home.bytes'), file);
if (process.argv[2]) fs.writeFileSync(process.argv[2], file);
const cap = s => s[0].toUpperCase() + s.slice(1);
fs.writeFileSync(path.join(root, 'Scripts/Home/HomeTiles.cs'), `namespace Autonomia
{
    /// <summary>The sheets in Resources/Home/home.bytes, in order. Written by Tools/HomeTextures/paint.js: do not edit by hand.</summary>
    public enum HomeTile
    {
        ${all.map(a => cap(a[0])).join(', ').replace(/(.{100,130}?), /g, '$1,\n        ')}
    }
}
`);
console.log(all.length + ' sheets, ' + Math.round(file.length / 1024) + ' KB');
// the pine log for the normal block sheets (Resources/Blocks): flaky orange-brown bark and pale rings
if (process.argv.includes('-log') || !fs.existsSync(path.join(root, 'Resources/Blocks/pinelog.bytes'))) {
  const W4 = 256, F = f => new Sheet(n, 4).fill(f), g = field(W4, (u, v, x, y) => { const c = worley(u + 0.02 * noise(u, v, 8, 8, 1), v, 26, 14, 800, 0.95); return smooth(0, 0.3, c.edge) * 1.1 + (hash(c.id, 1, 801) - 0.5) * 0.5 + fbm(u, v, 40, 20, 802, 3) * 0.4; });
  const bark = F((u, v, x, y) => { const l = lit(g, x, y, 2), h = g(x, y); return mul(mix(hex(0x4a2c1c), mix(hex(0xa8683f), hex(0x8d7560), fbm(u, v, 6, 6, 803, 3)), clamp(h * 0.75)), 1 + l * 0.5); });
  const top = F((u, v, x, y) => { const a = x % n - 31.5, b = y % n - 31.5, d = lerp(Math.hypot(a, b), Math.max(Math.abs(a), Math.abs(b)), 0.5) / 32 + (fbm(u, v, 12, 12, 804, 3) - 0.5) * 0.1; return d > 0.88 ? bark.get(x, y) : mul(mix(hex(0xb98a52), hex(0xe6c48c), 0.5 + 0.4 * Math.sin(d * 55)), d > 0.82 ? 0.7 : 1); });
  for (const [name, s] of [['pinelog', bark], ['pinelogtop', top]]) { for (let i = 0; i < s.d.length; i++) s.d[i] = 255 * Math.pow(clamp(s.d[i] / 255), 0.85); fs.writeFileSync(path.join(root, 'Resources/Blocks', name + '.bytes'), png(W4, W4, s.d, 3)); }
}
