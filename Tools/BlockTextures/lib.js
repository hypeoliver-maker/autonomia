// Small painting kit for paint.js: repeating noise, sheets that wrap over their edges, PNG writing.
const zlib = require('zlib'), fs = require('fs');
const clamp = (v, a = 0, b = 1) => v < a ? a : v > b ? b : v, lerp = (a, b, t) => a + (b - a) * t;
const smooth = (a, b, x) => { x = clamp((x - a) / (b - a)); return x * x * (3 - 2 * x); };
function hash(x, y, s = 0) {
  let h = Math.imul(x | 0, 374761393) ^ Math.imul(y | 0, 668265263) ^ Math.imul(s | 0, 1440662683);
  h = Math.imul(h ^ (h >>> 13), 1274126177); h = Math.imul(h ^ (h >>> 15), 2246822519); return ((h ^ (h >>> 13)) >>> 0) / 4294967296;
}
function rng(seed) { let a = seed | 0; return () => { a = a + 0x6D2B79F5 | 0; let t = Math.imul(a ^ a >>> 15, 1 | a); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
const mod = (a, n) => ((a % n) + n) % n;
// periodic gradient noise; u,v = position in the sheet (0..1), cx,cy = whole cells across the sheet. About 0..1.
function noise(u, v, cx, cy, s) {
  const x = u * cx, y = v * cy, xi = Math.floor(x), yi = Math.floor(y), fx = x - xi, fy = y - yi;
  const g = (i, j) => { const a = hash(mod(xi + i, cx), mod(yi + j, cy), s) * 6.2831853; return Math.cos(a) * (fx - i) + Math.sin(a) * (fy - j); };
  const q = t => t * t * t * (t * (t * 6 - 15) + 10), a = q(fx), b = q(fy);
  return clamp(0.5 + 0.72 * lerp(lerp(g(0, 0), g(1, 0), a), lerp(g(0, 1), g(1, 1), a), b));
}
function fbm(u, v, cx, cy, s, oct = 4, gain = 0.5) { let a = 1, sum = 0, w = 0; for (let i = 0; i < oct; i++) { sum += a * noise(u, v, cx << i, cy << i, s + i * 17); w += a; a *= gain; } return sum / w; }
// periodic Voronoi: nearest and second nearest distance (in cells), the cell's id and the vector from its centre
function worley(u, v, cx, cy, s, jit = 0.9) {
  const x = u * cx, y = v * cy, xi = Math.floor(x), yi = Math.floor(y); let d1 = 9, d2 = 9, id = 0, vx = 0, vy = 0, wx = 0, wy = 0;
  for (let j = -2; j <= 2; j++) for (let i = -2; i <= 2; i++) {
    const a = mod(xi + i, cx), b = mod(yi + j, cy), px = xi + i + 0.5 + (hash(a, b, s) - 0.5) * jit, py = yi + j + 0.5 + (hash(a, b, s + 7) - 0.5) * jit;
    const dx = x - px, dy = y - py, d = Math.hypot(dx, dy);
    if (d < d1) { d2 = d1; wx = vx; wy = vy; d1 = d; id = b * cx + a; vx = dx; vy = dy; } else if (d < d2) { d2 = d; wx = dx; wy = dy; }
  }
  const ex = vx - wx, ey = vy - wy, el = Math.hypot(ex, ey) || 1;   // true distance to the border between the two
  return { d1, d2, id, vx, vy, edge: Math.abs((d2 * d2 - d1 * d1) / (2 * el)) };
}
const hex = h => [(h >> 16) & 255, (h >> 8) & 255, h & 255];
const mix = (a, b, t) => [lerp(a[0], b[0], t), lerp(a[1], b[1], t), lerp(a[2], b[2], t)];
const mul = (a, k) => [a[0] * k, a[1] * k, a[2] * k];
const pal = list => list.map(hex);
const step = (p, t) => p[clamp(Math.floor(t * p.length), 0, p.length - 1)];
const ramp = (p, t) => { t = clamp(t) * (p.length - 1); const i = Math.min(p.length - 2, Math.floor(t)); return mix(p[i], p[i + 1], t - i); };
// A sheet: span x span blocks of n x n pixels which repeats without a seam.
class Sheet {
  constructor(n, span) { this.n = n; this.span = span; this.w = n * span; this.d = new Float32Array(this.w * this.w * 3); }
  copy() { const s = new Sheet(this.n, this.span); s.d.set(this.d); return s; }
  i(x, y) { return (mod(y, this.w) * this.w + mod(x, this.w)) * 3; }
  get(x, y) { const i = this.i(x, y); return [this.d[i], this.d[i + 1], this.d[i + 2]]; }
  set(x, y, c, a = 1) { const i = this.i(x, y); for (let k = 0; k < 3; k++) this.d[i + k] = lerp(this.d[i + k], c[k], a); }
  scale(x, y, k) { this.set(x, y, mul(this.get(x, y), k)); }
  fill(f) { const w = this.w; for (let y = 0; y < w; y++) for (let x = 0; x < w; x++) this.set(x, y, f((x + 0.5) / w, (y + 0.5) / w, x, y)); return this; }
}
const field = (w, f) => { const h = new Float32Array(w * w); for (let y = 0; y < w; y++) for (let x = 0; x < w; x++) h[y * w + x] = f((x + 0.5) / w, (y + 0.5) / w, x, y); const g = (x, y) => h[mod(y, w) * w + mod(x, w)]; g.h = h; return g; };
// light from the upper left on a height field: about -1..1
const lit = (g, x, y, k = 1) => clamp(((g(x + 1, y) - g(x - 1, y)) * 0.6 + (g(x, y + 1) - g(x, y - 1)) * 0.8) * k, -1, 1);
// ch 3 = opaque sheet, 4 = overlay with alpha. Each line takes the filter that packs best.
function png(w, h, px, ch = 3) {
  const st = w * ch, raw = Buffer.alloc((st + 1) * h), cur = Buffer.alloc(st), prev = Buffer.alloc(st), line = Buffer.alloc(st);
  for (let y = 0; y < h; y++) {
    for (let i = 0; i < st; i++) cur[i] = clamp(Math.round(px[y * st + i]), 0, 255);
    let best = Infinity;
    for (let f = 0; f < 5; f++) {
      let sum = 0;
      for (let i = 0; i < st; i++) {
        const l = i >= ch ? cur[i - ch] : 0, u = prev[i], c = i >= ch ? prev[i - ch] : 0; let p = 0;
        if (f === 1) p = l; else if (f === 2) p = u; else if (f === 3) p = (l + u) >> 1; else if (f === 4) { const q = l + u - c, pa = Math.abs(q - l), pb = Math.abs(q - u), pc = Math.abs(q - c); p = pa <= pb && pa <= pc ? l : pb <= pc ? u : c; }
        const v = (cur[i] - p) & 255; line[i] = v; sum += v < 128 ? v : 256 - v;
      }
      if (sum < best) { best = sum; raw[y * (st + 1)] = f; line.copy(raw, y * (st + 1) + 1); }
    }
    cur.copy(prev);
  }
  const crcT = Array.from({ length: 256 }, (_, n) => { for (let k = 0; k < 8; k++) n = n & 1 ? 0xedb88320 ^ (n >>> 1) : n >>> 1; return n >>> 0; });
  const chunk = (t, d) => { const b = Buffer.alloc(12 + d.length); b.writeUInt32BE(d.length); b.write(t, 4); d.copy(b, 8); let c = ~0; for (let i = 4; i < 8 + d.length; i++) c = crcT[(c ^ b[i]) & 255] ^ (c >>> 8); b.writeUInt32BE(~c >>> 0, 8 + d.length); return b; };
  const head = Buffer.alloc(13); head.writeUInt32BE(w); head.writeUInt32BE(h, 4); head[8] = 8; head[9] = ch === 4 ? 6 : 2;
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', head), chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]);
}
module.exports = { fs, clamp, lerp, smooth, hash, rng, mod, noise, fbm, worley, hex, mix, mul, pal, step, ramp, Sheet, field, lit, png };
