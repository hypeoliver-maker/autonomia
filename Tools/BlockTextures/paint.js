// The realistic block textures (Oliver's choice, 22 Dec 2026: style 4, "Realistic and gritty", 64 x 64 per block).
// All of it is painted by this script; nothing is copied from another game or texture pack.
//   node Tools/BlockTextures/paint.js [names,comma,separated]
// writes PNG pictures (named .bytes, so Unity leaves them alone) into Assets/Resources/Blocks. World/BlockSheets.cs loads them.
// A sheet holds T x T blocks and repeats without a seam, so a field or a cliff does not show the same block over and over.
// The noise settings are written for a sheet of 4 blocks; m = T / 4 keeps every detail the same size on larger sheets.
const { fs, clamp, lerp, smooth, hash, rng, mod, noise, fbm, worley, hex, mix, mul, Sheet, field, lit, png } = require('./lib.js');
const path = require('path'), out = path.join(__dirname, '../../Assets/Resources/Blocks'), n = 64;

function kit(T) {
  const m = T / 4, w = n * T, S = f => new Sheet(n, T).fill(f);
  return {
    T, m, w, S, N: (u, v, cx, cy, s) => noise(u, v, cx * m, cy * m, s), F: (u, v, cx, cy, s, o, g) => fbm(u, v, cx * m, cy * m, s, o, g),
    W: (u, v, cx, cy, s, j) => worley(u, v, cx * m, cy * m, s, j), H: f => field(w, f),
    shade: (g, k, base) => S((u, v, x, y) => { const l = lit(g, x, y, k), c = base(u, v, x, y, g(x, y)); return mul(c, 1 + l * (l > 0 ? 0.55 : 0.6)); }),
    each: f => { for (let ty = 0; ty < T; ty++) for (let tx = 0; tx < T; tx++) f(tx, ty); },
  };
}

// ---- soil and grass: crumbs of three sizes, stones and roots; single blades, dark at the root ----------------------
function dirt(k) {
  const { T, w, N, F, W, H, shade } = k;
  const soil = H((u, v, x, y) => { const a = W(u, v, 26, 26, 500), b = W(u, v, 60, 60, 501); return F(u, v, 12, 12, 502, 5, 0.6) * 1.1 + (1 - a.d1) * 0.34 * (hash(a.id, 0, 503) > 0.35 ? 1 : 0.2) + (1 - b.d1) * 0.16 + hash(x, y, 504) * 0.1; });
  const s = shade(soil, 4.2, (u, v, x, y, h) => mul(mix(hex(0x49331f), hex(0x82603f), clamp((h - 0.6) * 1.1 + (hash(x, y, 505) - 0.5) * 0.3)), 0.62 + h * 0.42));
  const r = rng(506);
  for (let i = 0; i < 9 * T * T; i++) {
    const x = r() * w, y = r() * w, rx = 1.5 + r() * 3.4, ry = 1.2 + r() * 2.4, c = mix(hex(0x8f8574), hex(0x6d625a), r());
    for (let j = -ry - 2; j <= ry + 2; j++) for (let q = -rx - 2; q <= rx + 2; q++) {
      const d = Math.hypot(q / rx, j / ry) + (N(mod(x + q, w) / w, mod(y + j, w) / w, 40, 40, 507) - 0.5) * 0.35, X = Math.round(x + q), Y = Math.round(y + j);
      if (d < 1) s.set(X, Y, mul(c, clamp(1 - (q / rx * 0.35 + j / ry * 0.5) * d + (hash(X, Y, 507) - 0.5) * 0.22, 0.35, 1.5))); else if (d < 1.45) s.scale(X, Y, j + q > 0 ? 0.55 : 0.8);
    }
  }
  for (let i = 0; i < 3 * T * T; i++) { let x = r() * w, y = r() * w, a = r() * 6.28; const len = 10 + r() * 18; for (let j = 0; j < len; j++) { s.set(Math.round(x), Math.round(y), hex(0xa58a63), 0.8); s.scale(Math.round(x), Math.round(y) + 1, 0.55); x += Math.cos(a); y += Math.sin(a); a += (r() - 0.5) * 0.6; } }
  return s;
}
const hue = (t, dry) => dry ? mix(hex(0x8e8147), hex(0xb7a567), t) : mix(hex(0x3b5b21), hex(0x82a23c), t);
function grassTop(k) {
  const { T, w, N, S } = k, s = S((u, v, x, y) => mul(mix(hex(0x1d2912), hex(0x30421b), N(u, v, 20, 20, 510)), 0.7 + hash(x, y, 511) * 0.5)), r = rng(512), count = 300 * T * T;
  for (let i = 0; i < count; i++) {
    let x = r() * w, y = r() * w, a = -1.57 + (r() - 0.5) * 2.6; const dry = r() < 0.09, l = N(x / w, y / w, 10, 10, 513), len = 6 + r() * 11, c = mul(hue(clamp(r() * 0.6 + l * 0.5), dry), 0.68 + i / count * 0.5), wide = r() < 0.5, b = (r() - 0.5) * 0.09;
    for (let j = 0; j < len; j++) { const t = j / len, q = lerp(0.5, 1.3, t); s.set(Math.round(x), Math.round(y), mul(c, q)); if (wide && t < 0.7) s.set(Math.round(x) + 1, Math.round(y), mul(c, q * 0.72)); x += Math.cos(a); y += Math.sin(a); a += b; }
  }
  return s;
}
function grassSide(k) {
  const { w, N, each } = k, s = dirt(k), r = rng(515);
  each((tx, ty) => {
    const y0 = ty * n;
    for (let q = 0; q < n; q++) { const x = tx * n + q, d = Math.round(9 + 8 * N((x + 0.5) / w, 0.5, 28, 4, 516 + ty) + hash(x, ty, 517) * 3); for (let y = 0; y < d + 6; y++) if (y < d) s.set(x, y0 + y, mul(mix(hex(0x2f3a1c), hex(0x4c5a2b), hash(x, y0 + y, 518)), lerp(1.05, 0.65, y / d))); else s.scale(x, y0 + y, lerp(0.5, 0.95, (y - d) / 6)); }
    for (let i = 0; i < 150; i++) {
      const x = tx * n + r() * n, up = r() < 0.45, dry = r() < 0.12, len = up ? 5 + r() * 6 : 6 + r() * 12, c = mul(hue(r(), dry), 0.7 + r() * 0.35), y = up ? y0 + len + r() * 5 : y0 + r() * 5; let px = x, py = y, a = (up ? -1.57 : 1.57) + (r() - 0.5) * 0.9;
      for (let j = 0; j < len; j++) { if (py < y0 || py >= y0 + 24) break; s.set(Math.round(px), Math.floor(py), mul(c, up ? lerp(0.65, 1.3, j / len) : lerp(1.15, 0.72, j / len))); px += Math.cos(a) * 0.8; py += Math.sin(a); a += (r() - 0.5) * 0.2; }
    }
  });
  return s;
}

// ---- rock: broken faces at three sizes, fine grit, open cracks ------------------------------------------------------
const rock = ({ m, N, F, W, H }, s, cx, cy, tilt, rough, frac) => H((u, v, x, y) => {
  const a = u + 0.03 / m * (N(u, v, 12, 12, s) - 0.5), b = v + 0.03 / m * (N(u, v, 12, 12, s + 1) - 0.5), c = W(a, b, cx, cy, s + 2), d = W(a, b, cx * 3, cy * 3, s + 3);
  const plane = (q, k) => (hash(q.id, 1, s) - 0.5) * q.vx * k + (hash(q.id, 2, s) - 0.5) * q.vy * k + hash(q.id, 3, s) * 0.25, gap = smooth(0.5, 0.66, N(u, v, 13, 13, s + 6));
  return plane(c, tilt * 1.7) + plane(d, tilt * 0.8) + (F(u, v, 18, 18, s + 4, 5, 0.66) - 0.5) * rough * 1.5 + hash(x, y, s + 5) * 0.1 - smooth(0.035, 0, c.edge) * frac * gap - smooth(0.06, 0, d.edge) * 0.12 * (1 - gap);
});
function soft(k) {
  const { m, N, F, W, H, shade } = k;
  const g = H((u, v, x, y) => { const q = v + 0.02 / m * (N(u, v, 8, 8, 520) - 0.5), bed = N(u, q, 7, 20, 521), pit = W(u, v, 34, 34, 522); return bed * 0.5 + (F(u, v, 16, 16, 523, 5, 0.62) - 0.5) * 0.9 + hash(x, y, 524) * 0.09 - (hash(pit.id, 0, 525) > 0.72 ? smooth(0.42, 0.1, pit.d1) * 0.5 : 0) - smooth(0.5, 0.75, N(u, v, 14, 10, 528)) * smooth(0.16, 0, Math.abs(N(u, q, 3, 44, 526) - 0.5)) * 0.4; });
  return shade(g, 2.5, (u, v, x, y, h) => mix(mul(mix(hex(0x98876b), hex(0xc9b999), clamp(h * 0.9 + 0.15)), 0.78 + h * 0.24), hex(0xa07446), smooth(0.58, 0.8, N(u, v, 9, 14, 527)) * 0.4));
}
const stone = k => k.shade(rock(k, 530, 9, 9, 0.75, 0.75, 0.5), 2.7, (u, v, x, y, h) => {
  const c = mix(hex(0x5c5c5a), hex(0x918f89), clamp(0.45 + h * 0.6)), f = hash(x, y, 536);
  return mix(f > 0.955 ? mul(c, 1.35) : f < 0.05 ? mul(c, 0.6) : c, hex(0x5f6e33), smooth(0.56, 0.7, k.F(u, v, 10, 10, 537, 3) + (hash(x, y, 538) - 0.5) * 0.12) * 0.72);
});
const hard = k => k.shade(rock(k, 540, 7, 15, 1.15, 0.5, 0.45), 3.0, (u, v, x, y, h) => {
  const c = mix(hex(0x27292f), hex(0x4b4e57), clamp(0.4 + h * 0.6));
  return hash(x, y, 546) > 0.996 ? hex(0x8f96a2) : mix(c, hex(0x5a4438), smooth(0.68, 0.85, k.F(u, v, 8, 8, 547, 3)) * 0.5);
});

// ---- ores: see-through pictures that BlockSheets lays over soft or regular stone ------------------------------------
class Overlay {
  constructor(T) { this.w = n * T; this.d = new Float32Array(this.w * this.w * 4); }
  put(x, y, c) { const i = (mod(y, this.w) * this.w + mod(x, this.w)) * 4; for (let q = 0; q < 3; q++) this.d[i + q] = c[q]; this.d[i + 3] = 255; }
  dark(x, y, k) { const i = (mod(y, this.w) * this.w + mod(x, this.w)) * 4; if (this.d[i + 3] === 255) return; this.d[i + 3] = Math.max(this.d[i + 3], (1 - k) * 255 * 0.98); }
}
// Pocket centres and sizes stay inside the block, so a pocket is never cut at its edge.
function pockets(tx, ty, seed, count, rmin, rmax, gap) {
  const r = rng(seed + tx * 71 + ty * 1009), list = [];
  for (let tries = 0; list.length < count && tries < 900; tries++) {
    const size = lerp(rmax, rmin, list.length / Math.max(1, count - 1)) * (0.9 + r() * 0.2), e = size + 1.5, p = { x: e + r() * (n - 2 * e), y: e + r() * (n - 2 * e), r: size, a: r() * 6.283, k: r() };
    if (list.every(o => Math.hypot(o.x - p.x, o.y - p.y) > (o.r + p.r) * gap + n / 24)) list.push(p);
  }
  return list.map(p => ({ ...p, x: p.x + tx * n, y: p.y + ty * n }));
}
// raw metal in broken pockets with a dark contact edge
const metal = (seed, dark, light, spark, extra) => k => {
  const { T, w, N, F, W, H, each } = k, s = new Overlay(T), g = H((u, v, x, y) => F(u, v, 40, 40, seed + 1, 3, 0.6) * 1.2 + W(u, v, 44, 44, seed + 2).d1 * 0.6 + hash(x, y, seed + 9) * 0.06);
  each((tx, ty) => { for (const p of pockets(tx, ty, seed, 5, 6, 12.5, 0.85)) for (let y = Math.floor(p.y - 17); y <= p.y + 17; y++) for (let x = Math.floor(p.x - 17); x <= p.x + 17; x++) {
    if (Math.floor(x / n) !== tx || Math.floor(y / n) !== ty) continue;
    const dx = x - p.x, dy = y - p.y, c = Math.cos(p.a), q = Math.sin(p.a), d = Math.hypot((dx * c + dy * q) * 0.8, (dy * c - dx * q) * 1.15) / p.r + (F((x + 0.5) / w, (y + 0.5) / w, 28, 28, seed + 3, 3, 0.6) - 0.5) * 1.25;
    if (d < 0.92) {
      const l = lit(g, x, y, 3.4) - (dx + dy) / p.r * 0.2; let c = mix(hex(dark), hex(light), clamp(0.42 + l * 0.75));
      if (extra !== undefined && N((x + 0.5) / w, (y + 0.5) / w, 30, 30, seed + 4) > 0.64) c = mix(c, hex(extra), 0.7);
      if (l > 0.55 && hash(x, y, seed + 5) > 0.35) c = hex(spark); s.put(x, y, d > 0.8 ? mul(c, 0.6) : c);
    } else if (d < 1.22) s.dark(x, y, dx + dy > 0 ? 0.5 : 0.72);
  } });
  return s;
};
// gems: rough crystals with flat cut faces, scratched and chipped
const gem = (seed, dark, light, spark) => k => {
  const s = new Overlay(k.T);
  k.each((tx, ty) => pockets(tx, ty, seed, 6, 5, 11, 0.8).forEach((p, at) => {
    const r = rng(seed + tx * 31 + ty * 977 + at * 7), c = 6, v = [];
    for (let i = 0; i < c; i++) { const a = (i + (r() - 0.5) * 0.4) / c * 6.2832, long = 1.12 - 0.42 * Math.abs(Math.sin(a)); v.push([Math.cos(a) * p.r * long, Math.sin(a) * p.r * long]); }
    const ca = Math.cos(p.a), sa = Math.sin(p.a), P = v.map(([a, b]) => [a * ca - b * sa, a * sa + b * ca]);
    const E = P.map((a, i) => { const b = P[(i + 1) % c], dx = b[0] - a[0], dy = b[1] - a[1], l = Math.hypot(dx, dy); return [dy / l, -dx / l, (dy * a[0] - dx * a[1]) / l]; });
    const R = Math.ceil(p.r * 1.5);
    for (let y = Math.floor(p.y) - R; y <= p.y + R; y++) for (let x = Math.floor(p.x) - R; x <= p.x + R; x++) {
      if (Math.floor(x / n) !== tx || Math.floor(y / n) !== ty) continue;
      const X = x + 0.5 - p.x, Y = y + 0.5 - p.y; let far = -1e9, near = -1e9, face = 0;
      E.forEach((e, i) => { const d = e[0] * X + e[1] * Y - e[2], q = e[0] * (X + p.r * 0.14) + e[1] * (Y + p.r * 0.18) - e[2] * 0.5; if (d > far) far = d; if (q > near) { near = q; face = i; } });
      if (far > 0) { if (far < 3) s.dark(x, y, X + Y > 0 ? 0.42 : 0.68); continue; }
      const front = near < 0, l = front ? 0.62 : 0.5 - (E[face][0] * 0.5 + E[face][1] * 0.75) * 0.55, grit = (hash(x, y, seed + 3) - 0.5) * 0.14 + (hash(Math.floor((X * ca + Y * sa) / 1.6), at, seed + 4) - 0.5) * 0.16;
      let q = mix(hex(dark), hex(light), clamp(l + grit)); if (Math.abs(near) < 0.75 && l > 0.45) q = mix(q, hex(spark), 0.75); if (far > -1.1) q = mul(q, 0.55);
      if (front && X + Y * 1.6 < -p.r * 0.18 && X + Y * 1.6 > -p.r * 0.42) q = mix(q, hex(spark), 0.5); s.put(x, y, q);
    }
  }));
  return s;
};
// oil soaking down through regular stone
const oil = k => {
  const { w, N, F } = k, s = new Overlay(k.T);
  for (let y = 0; y < w; y++) for (let x = 0; x < w; x++) { const u = (x + 0.5) / w, v = (y + 0.5) / w, f = N(u + 0.03 / k.m * (N(u, v, 10, 10, 744) - 0.5), v, 22, 5, 742) + (F(u, v, 30, 18, 743, 3) - 0.5) * 0.5, a = smooth(0.42, 0.62, f), i = (y * w + x) * 4, sheen = smooth(0.72, 0.8, f) * smooth(0.55, 0.75, N(u, v, 34, 12, 745)); const c = mix(hex(0x101013), hex(0x4a4258), sheen * 0.7); for (let q = 0; q < 3; q++) s.d[i + q] = c[q]; s.d[i + 3] = a * 232; }
  return s;
};

// ---- wood: long deep furrows between ridges; growth rings; sawn boards with knots, nails and splits --------------
function bark(k, deep, ridge, lichen, amber) {
  const { T, m, w, N, F, W, H, shade } = k;
  const g = H((u, v, x, y) => { const a = u + 0.044 / m * (F(u, v, 8, 10, 580, 3) - 0.5), c = W(a, v, 26, 7, 581, 0.95); return smooth(0, 0.34, c.edge) + (N(a, v, 110, 18, 582) - 0.5) * 0.5 + (F(u, v, 40, 24, 583, 3, 0.6) - 0.5) * 0.5 + hash(x, y, 584) * 0.08; });
  const s = shade(g, 2.1, (u, v, x, y, h) => mix(mul(mix(hex(deep), hex(ridge), clamp(h * 0.72)), 0.6 + clamp(h) * 0.5), hex(lichen), smooth(0.62, 0.8, F(u, v, 9, 9, 585, 3)) * 0.45 * clamp(h)));
  if (amber) { const r = rng(586); for (let i = 0; i < 1.4 * T * T; i++) { const x = r() * w, y = r() * w, q = 2 + r() * 2.2, len = 4 + r() * 9; for (let j = -4; j < len + 4; j++) for (let z = -5; z <= 5; z++) { const d = Math.hypot(z / (q * (j > len * 0.6 ? 1.1 : 0.7)), j < 0 ? j / q : j > len ? (j - len) / q : 0); if (d < 1) s.set(Math.round(x + z), Math.round(y + j), mix(hex(0x9c5516), hex(0xf0a83e), clamp(0.55 - z / q * 0.4 - d * 0.2 + (hash(z, j, 587) - 0.5) * 0.2))); else if (d < 1.4) s.scale(Math.round(x + z), Math.round(y + j), 0.6); } } }
  return s;
}
const log = k => bark(k, 0x3a2d22, 0x86705a, 0x66724a), rubberLog = k => bark(k, 0x5a4937, 0xc2ab84, 0x8b9668, true);
function logTop(k) {
  const { N, F, S } = k, edge = log(k), ringAt = (x, y) => { const a = Math.abs((mod(x, n) + 0.5) / n * 2 - 1), b = Math.abs((mod(y, n) + 0.5) / n * 2 - 1); return lerp(Math.hypot(a, b), Math.max(a, b), 0.55); };
  return S((u, v, x, y) => {
    const d = ringAt(x, y) + (F(u, v, 12, 12, 590, 4) - 0.5) * 0.16; if (d > 0.88) return mul(edge.get(x, y), 0.9);
    const s = Math.sin(d * 62 + N(u, v, 20, 20, 591) * 3), at = Math.floor(y / n) * 9 + Math.floor(x / n), ang = Math.atan2(mod(y, n) - 31.5, mod(x, n) - 31.5), ray = noise((ang / 6.2832 + 1) % 1, 0.5, 34, 2, 592 + at);
    let c = mix(hex(0x8a6a45), hex(0xba9767), clamp(0.55 + s * 0.35 + (hash(x, y, 593) - 0.5) * 0.4)); c = mul(c, 1.04 - d * 0.22); if (ray > 0.7 && d > 0.12 && d < 0.72 + hash(Math.floor(ang * 5), at, 594) * 0.2) c = mul(c, 0.62); return d > 0.82 ? mul(c, 0.55) : c;
  });
}
function planks(k) {
  const { T, m, w, N, H, shade } = k, board = (x, y) => { const b = Math.floor(y / 16), off = Math.floor(hash(b, 1, 600) * n); return [b, mod(x + off, n), hash(b, Math.floor(mod(x + off, w) / n), 601)]; };
  const g = H((u, v, x, y) => { const [b, , run] = board(x, y), q = y % 16, along = u + Math.round(run * 9) / (9 * m); return N(along, v + 0.006 / m * Math.sin(u * 25.13 * m + b), 9, 128, 602) * 0.75 + N(along, v, 34, 128, 603) * 0.35 + hash(x, y, 604) * 0.07 - (q > 14 || q < 1 ? 0.8 : 0); });
  const s = shade(g, 1.7, (u, v, x, y, h) => {
    const [, j, run] = board(x, y), q = y % 16; let c = mul(mix(hex(0x6a4c30), hex(0xac8559), clamp(h)), 0.8 + run * 0.32); c = mix(c, hex(0x8b8272), run > 0.6 ? 0.28 : 0.08);
    if (q >= 15) c = mul(c, 0.28); else if (q === 14 || q === 0) c = mul(c, 0.72); if (j < 1) c = mul(c, 0.3); else if (j < 2 || j > n - 2) c = mul(c, 0.75);
    const nx = Math.min(Math.abs(j - 5), Math.abs(j - n + 5)), ny = Math.abs(q - (4 + Math.floor(run * 7.9))), nd = Math.hypot(nx, ny); if (nd < 1.5) c = nd < 0.8 ? hex(0x8a8580) : hex(0x2c2624); else if (nx < 1.5 && ny < 4) c = mul(c, 0.72);
    const kd = Math.hypot((j - 14 - run * 34) * 0.7, q - 7.5); if (run > 0.35 && kd < 4.2) c = mul(mix(hex(0x3c2616), c, smooth(1.2, 4.2, kd)), 0.9 + 0.2 * Math.sin(kd * 4)); return c;
  });
  const r = rng(606);
  for (let i = 0; i < 2 * T * T; i++) { let x = r() * w, y = Math.floor(r() * T * 4) * 16 + 3 + r() * 9; const len = 8 + r() * 22; for (let j = 0; j < len; j++) { s.scale(Math.round(x), Math.round(y), 0.4); s.scale(Math.round(x), Math.round(y) + 1, 1.2); x++; y += (r() - 0.5) * 0.35; } }
  return s;
}

// ---- water and leaves -----------------------------------------------------------------------------------------------
function water(k) {
  const { m, N, F, H, S } = k, g = H((u, v) => { const q = 0.03 / m * (N(u, v, 6, 6, 610) - 0.5); return F(u + q, v + q * 2, 9, 15, 611, 4, 0.5) * 2.2 + (1 - Math.abs(N(u + q, v, 14, 22, 612) * 2 - 1)) * 0.35; });
  return S((u, v, x, y) => { const l = lit(g, x, y, 3.2), h = g(x, y), c = mix(hex(0x12303a), hex(0x2c5a63), clamp(0.45 + l * 0.7 + (h - 1.3) * 0.25)); return l > 0.42 ? mix(c, hex(0xa9c6cc), smooth(0.42, 0.95, l) * 0.8) : c; });
}
const leaves = (seed, deep, mid, light) => k => {
  const { T, w, S } = k, s = S((u, v, x, y) => mul(hex(deep), 0.7 + hash(x, y, seed) * 0.6)), r = rng(seed + 1), count = 130 * T * T;
  for (let i = 0; i < count; i++) {
    const x = r() * w, y = r() * w, a = r() * 6.283, len = 4 + r() * 3.5, wd = len * 0.48, c = mul(mix(hex(mid), hex(light), r()), 0.6 + i / count * 0.55), ca = Math.cos(a), sa = Math.sin(a);
    for (let j = -9; j <= 9; j++) for (let q = -9; q <= 9; q++) { const p = q * ca + j * sa, z = j * ca - q * sa, e = Math.hypot(p / len, z / wd / (1 + 0.22 * Math.cos(p * 2.2))); if (e < 1) { let f = 1 + (z < 0 ? 0.13 : -0.13) * (sa > 0 ? 1 : -1) - (q + j) * 0.022; if (Math.abs(z) < 0.5) f *= 1.25; if (e > 0.82) f *= 0.75; s.set(Math.round(x + q), Math.round(y + j), mul(c, f)); } else if (e < 1.25 && j + q > 0) s.scale(Math.round(x + q), Math.round(y + j), 0.75); }
  }
  return s;
};
// sprays of needles hanging from short twigs
function needles(k) {
  const { T, w, S } = k, s = S((u, v, x, y) => mul(hex(0x10211c), 0.7 + hash(x, y, 640) * 0.6)), r = rng(641), count = 46 * T * T;
  for (let i = 0; i < count; i++) {
    let x = r() * w, y = r() * w; const d = r() < 0.5 ? 1 : -1, z = 0.62 + i / count * 0.5, len = 13 + r() * 12, c = mix(hex(0x2c5142), hex(0x6f9670), r());
    for (let j = 0; j < len; j++) {
      s.set(Math.round(x), Math.round(y), mul(hex(0x4d3a28), z)); if (j % 2 === 0) for (const up of [-1, 1]) { const nl = 4 + r() * 4.5, a = up * (0.75 + r() * 0.35) + 0.25; for (let q = 1; q < nl; q++) s.set(Math.round(x + d * Math.cos(a) * q), Math.round(y + Math.sin(a) * q), mul(c, z * lerp(0.75, 1.3, q / nl))); }
      x += d * 0.95; y += 0.34;
    }
  }
  return s;
}
// the rubber tree: long smooth leaves in threes, hanging from one point, fresh green and glossy with a pale middle line; the young ones are copper red
function rubberLeaves(k) {
  const { T, w, S } = k, s = S((u, v, x, y) => mul(hex(0x122010), 0.7 + hash(x, y, 660) * 0.6)), r = rng(661), count = 34 * T * T;
  for (let i = 0; i < count; i++) {
    const x = r() * w, y = r() * w, down = 1.57 + (r() - 0.5) * 1.3, young = hash(i, 5, 662) < 0.13, tone = mul(young ? mix(hex(0x8a3f22), hex(0xc07a3c), r()) : mix(hex(0x2c6420), hex(0x6aa838), r()), 0.5 + i / count * 0.6);
    for (const turn of [-0.78, 0.78, 0]) {
      const a = down + turn + (r() - 0.5) * 0.2, ca = Math.cos(a), sa = Math.sin(a), len = (turn ? 8.5 : 10.5) + r() * 2.5, wd = len * 0.36, side = 0.9 + r() * 0.2;
      for (let j = -14; j <= 28; j++) for (let q = -28; q <= 28; q++) {
        const p = q * ca + j * -sa, z = j * ca + q * sa, t = p / (2 * len);      // p along the leaf from its stalk, z across it
        if (t < 0.02 || t > 1) continue;
        const half = wd * Math.pow(Math.sin(Math.PI * Math.pow(t, 0.8)), 0.8), e = Math.abs(z) / half;
        if (!(e < 1)) continue;
        let f = side * (z < 0 ? 1.12 : 0.86) * (1.06 - 0.25 * t); if (e > 0.82) f *= 0.72;
        const gloss = z < 0 ? smooth(0.55, 0.1, Math.abs(e - 0.45)) * smooth(0.1, 0.4, t) * smooth(0.85, 0.5, t) * 0.34 : 0;
        const c = Math.abs(z) < 0.55 ? mix(tone, hex(0xd2e0a0), 0.45) : mix(mul(tone, f), hex(0xe2f0c0), gloss);
        s.set(Math.round(x + q), Math.round(y - j), c);
      }
    }
  }
  return s;
}
function berryBush(k) {
  const s = leaves(620, 0x1d2914, 0x3f5825, 0x7e9743)(k), r = rng(651);
  for (let i = 0; i < 15 * k.T * k.T; i++) { const x = r() * k.w, y = r() * k.w, q = 2.7 + r() * 0.9; for (let j = -5; j <= 5; j++) for (let z = -5; z <= 5; z++) { const d = Math.hypot(z, j) / q; if (d < 1) s.set(Math.round(x + z), Math.round(y + j), Math.hypot(z + 1, j + 1) < 0.9 ? hex(0xf0a0a0) : mul(hex(0xb4202f), clamp(1.1 - (z + j) * 0.09 - d * 0.25, 0.4, 1.3))); else if (d < 1.4) s.scale(Math.round(x + z), Math.round(y + j), 0.6); } }
  return s;
}

// ---- the goblin fortress and the dwarf kingdom (Oliver, 25 Dec 2026) -----------------------------------------------
// Cut stone in courses: every course is 'high' px, its stones 'wide' px and shifted. Gives the stone's id, and how far its edge is.
const course = (w, wide, high, seed, rough) => (x, y) => {
  const row = Math.floor(mod(y, w) / high), X = mod(x + (row % 2) * wide / 2 + (hash(row, 3, seed) < 0.3 ? wide / 4 : 0), w), col = Math.floor(X / wide), a = X - col * wide, b = mod(y, high);
  return { id: row * 97 + col, a, b, edge: Math.min(a, wide - a, b, high - b) - rough * (hash(x >> 2, y >> 2, seed + 1) - 0.5) };
};
// big heavy blocks with calm faces and a dark joint (Oliver, 25 Dec 2026: cleaner)
const fortStone = k => {
  const c = course(k.w, 128, 64, 800, 1.6), g = k.H((u, v, x, y) => { const q = c(x, y), r = hash(q.id, 1, 801), n1 = k.F(u, v, 16, 16, 802, 5, 0.62); return (n1 - 0.5) * 1.15 + (1 - k.W(u, v, 24, 24, 803).d1) * 0.32 + r * 0.25 + smooth(0, 5, q.edge) * 0.85 + hash(x, y, 804) * 0.08; });
  return k.shade(g, 2.1, (u, v, x, y, h) => {
    const q = c(x, y), t = hash(q.id, 2, 805); let s = mix(hex(0x5d5d60), hex(0x86868a), clamp((h - 0.5) * 0.4 + t * 0.4 + 0.12));
    s = mix(s, hex(0x57503f), smooth(0.6, 0.8, k.F(u, v, 9, 9, 806, 3)) * 0.22);
    if (q.edge < 1.8) s = mul(s, 0.42); else if (q.edge < 3.4) s = mul(s, 0.8); return s;
  });
};
// brown iron plates, one a block, with rivets, dents and rust running down from them
const fortPlate = k => {
  const at = (x, y) => { const a = mod(x, n), b = mod(y, n); return { a, b, e: Math.min(a, n - 1 - a, b, n - 1 - b), r: Math.hypot(Math.min(Math.abs(a - 7.5), Math.abs(a - 56)), Math.min(Math.abs(b - 7.5), Math.abs(b - 56), Math.abs(b - 32))) }; };
  const g = k.H((u, v, x, y) => { const q = at(x, y); return k.F(u, v, 10, 10, 811, 4, 0.55) * 0.9 + smooth(0, 3, q.e) * 0.6 + (q.r < 4 ? Math.sqrt(16 - q.r * q.r) * 0.32 : 0) + hash(x, y, 812) * 0.05 - (Math.abs(q.e - 13) < 1 ? 0.18 : 0); });
  return k.shade(g, 2.3, (u, v, x, y, h) => {
    const q = at(x, y); let s = mix(hex(0x4a3527), hex(0x7d5b40), clamp(k.F(u, v, 12, 14, 813, 4) * 1.3 - 0.2));
    s = mix(s, hex(0x9c5a2c), smooth(0.62, 0.85, k.N(u, v, 40, 8, 814)) * 0.25); s = mix(s, hex(0x9a968f), smooth(0.7, 0.85, k.F(u, v, 26, 26, 815, 3)) * 0.2);
    if (q.r < 4) s = mix(s, hex(0xa79a88), 0.35); else if (q.r < 5.4) s = mul(s, 0.55); return q.e < 1 ? mul(s, 0.35) : s;
  });
};
// The goblins' flag, one picture of 3 x 4 blocks: crimson cloth, a black hem with bone stitches, a row of fangs, a great tusked skull over
// crossed blades. The fourth column is the pennant, its pole end at the top.
const fortBanner = k => {
  const seg = (x, y, a, b, c, d) => { const X = c - a, Y = d - b, t = clamp(((x - a) * X + (y - b) * Y) / (X * X + Y * Y)); return [Math.hypot(x - a - X * t, y - b - Y * t), t]; };
  const skull = (x, y) => {                        // 1 bone, 2 a hollow in it, 0 cloth; x from the middle, y from the skull's middle
    x = Math.abs(x);
    const eye = Math.hypot((x - 17) / 11.5, (y + 1 - (17 - x) * 0.42) / 9) < 1, nose = y > 9 && y < 21 && x < (y - 8) * 0.42 && x > 0.8;
    const head = Math.hypot(x / 39, (y + 9) / 34) < 1 || x < 30 - Math.max(0, y - 14) * 0.45 && y > 0 && y < 31;
    const ear = x > 30 && x < 66 && Math.abs(y + 12 + (x - 30) * 0.42) < 12 * (1 - (x - 30) / 37), jaw = x < 21 - (y - 30) * 0.35 && y >= 34 && y < 50;
    const [d, t] = seg(x, y, 25, 38, 33, 8), tusk = d < 5.4 * (1 - t * 0.85);
    if (tusk) return 1; if (eye || nose) return 2; if (y > 30 && y < 34 && x < 21) return Math.floor(x + 100.5) % 7 < 2 ? 2 : 1;
    if (jaw && y < 39 && Math.floor(x + 103.5) % 7 < 2) return 2; return head || ear || jaw ? 1 : 0;
  };
  return k.S((u, v, x, y) => {
    const weave = 0.965 + ((x + y) % 2) * 0.05, soft = 0.9 + k.F(u, v, 5, 5, 822, 3) * 0.2, red = mul(mix(hex(0x7e1410), hex(0xb3261c), clamp(1.05 - y / 330)), weave * soft);
    const bone = q => mul(mix(hex(0xbcae8c), hex(0xf0e6cb), clamp(q)), weave * soft), black = mul(hex(0x241a1a), weave * soft), gold = mul(mix(hex(0x9a7430), hex(0xd8ae55), 0.5 + 0.5 * Math.sin((x + y) * 0.6)), weave);
    if (x >= 192) {                                // the pennant
      const a = Math.abs(x - 223.5); if (y < 10) return gold; if (y % 64 > 50 && y > 60) return black;
      const [d] = seg(a, y, 0, 26, 11, 40); if (y < 60 && (Math.hypot(a / 14, (y - 32) / 13) < 1 && !(Math.hypot((a - 6) / 4, (y - 31) / 3.6) < 1) || d < 0)) return bone(0.7); return red;
    }
    const m = x - 95.5, e = Math.min(x, 191 - x);
    if (y < 14) return y < 3 || y > 11 ? gold : black;
    if (y < 34 && Math.abs(mod(x, 24) - 12) < (34 - y) * 0.5) return bone(0.8);       // fangs
    if (e < 9) return e < 2 || e > 7 ? gold : Math.floor(y / 9) % 2 && e > 3 && e < 6 ? bone(0.6) : black;
    const s = skull(m, y - 106);
    if (s) return s === 1 ? bone(1.0 - Math.abs(m) / 110 - (y - 70) / 260) : black;
    if (skull(m - 3, y - 110) || skull(m, y - 102) || skull(m + 2, y - 106)) return black;           // its outline
    const [d, t] = seg(Math.abs(m), y, -52, 212, 74, 128), blade = 6.5 * (t > 0.3 ? 1 - Math.max(0, t - 0.85) * 5.5 : 0.45);      // two crossed blades
    const guard = seg(Math.abs(m), y, -22, 184, -8, 204)[0];
    if (y > 118 && d < blade) return t > 0.3 ? mul(d < 1.4 ? hex(0x70757c) : hex(0xb9bec4), weave) : gold; if (y > 118 && d < blade + 3) return black;
    return y > 214 && Math.abs(mod(y - Math.abs(mod(x, 96) - 48) * 0.6, 30)) < 6 ? black : red;
  });
};
// old bone: cream, a little darker in long fine lines
const fortBone = k => k.S((u, v, x, y) => mul(mix(hex(0xc9b98f), hex(0xf4ecd4), clamp(k.F(u, v, 3, 5, 825, 3) * 0.9 + 0.12)), 1 - smooth(0.62, 0.8, k.N(u, v, 40, 4, 826)) * 0.2));
// dark red iron, hammered smooth
const fortSpike = k => k.S((u, v, x, y) => mul(mix(hex(0x4a1f1a), hex(0x7d3429), clamp(k.F(u, v, 6, 6, 827, 4) * 1.1 - 0.05)), 1 - smooth(0.66, 0.84, k.N(u, v, 28, 6, 828)) * 0.25));
// dwarf work: large smooth green-grey stones, cut true, with a fine chisel line round each
const dwarfWork = (k, ruin) => {
  const c = course(k.w, 128, 64, 830, 0), g = k.H((u, v, x, y) => { const q = c(x, y), line = Math.abs(q.edge - 9) < 1.1 && !(ruin && hash(q.id, 5, 837) < 0.5); return k.F(u, v, 14, 14, 831, 5, 0.6) * (ruin ? 1.0 : 0.55) + smooth(0, 4, q.edge) * 0.8 - (line ? 0.34 : 0) + hash(x, y, 832) * 0.07 - (ruin ? smooth(0.05, 0, k.W(u, v, 6, 6, 833).edge) * 1.5 * smooth(0.4, 0.55, k.N(u, v, 7, 7, 834)) + (hash(q.id, 6, 838) < 0.3 ? smooth(0.55, 0.62, k.F(u, v, 12, 12, 839, 3)) * 0.5 : 0) : 0); });
  return k.shade(g, 2.2, (u, v, x, y, h) => {
    const q = c(x, y); let s = mix(hex(0x4b5b54), hex(0x87998d), clamp(k.F(u, v, 8, 10, 835, 4) * 0.9 - 0.05 + hash(q.id, 2, 836) * 0.3)); if (q.edge < 1.4) s = mul(s, 0.42);
    if (ruin) { s = mix(s, mix(hex(0x33421f), hex(0x6c7c38), hash(x, y, 840)), smooth(0.5, 0.68, k.F(u, v, 9, 9, 841, 4) + (h < 0.7 ? 0.12 : 0)) * 0.85); s = mul(s, 0.92); } return s;
  });
};
// angular runes: strokes on a 4 x 6 grid
const RUNES = [[[1, 0, 1, 6], [1, 0, 3, 2], [3, 2, 1, 4]], [[0, 0, 0, 6], [4, 0, 4, 6], [0, 2, 4, 4]], [[2, 0, 2, 6], [2, 0, 0, 2], [2, 0, 4, 2]], [[0, 0, 4, 6], [4, 0, 0, 6]], [[1, 0, 1, 6], [1, 1, 4, 0], [1, 3, 4, 2]],
  [[0, 6, 2, 0], [2, 0, 4, 6], [1, 3, 3, 3]], [[3, 0, 0, 3], [0, 3, 4, 3], [4, 3, 1, 6]], [[2, 0, 4, 2], [4, 2, 2, 4], [2, 4, 0, 2], [0, 2, 2, 0], [2, 4, 2, 6]]];
const near = (x, y, [a, b, c, d]) => { const X = c - a, Y = d - b, t = clamp(((x - a) * X + (y - b) * Y) / (X * X + Y * Y)); return Math.hypot(x - a - X * t, y - b - Y * t); };
const dwarfRune = k => {
  const s = dwarfWork(k, false);
  k.each((tx, ty) => { const rune = RUNES[Math.floor(hash(tx, ty, 850) * 8)]; for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) {
    const e = Math.min(x, y, 63 - x, 63 - y), d = Math.min(...rune.map(r => near((x - 20) / 6, (y - 13) / 6.3, r))) * 6, X = tx * n + x, Y = ty * n + y, worn = noise(X / k.w, Y / k.w, 9 * k.T, 9 * k.T, 851);
    if (e < 1) s.scale(X, Y, 0.45); const f = Math.abs(e - 5);
    const gold = q => mul(mix(hex(0x8a6420), hex(0xf0c55a), clamp(0.55 - q * 0.25 + (worn - 0.5) * 1.2)), 0.95 + hash(X, Y, 852) * 0.1);
    if (f < 1.6 && worn < 0.62) s.set(X, Y, gold(f * 0.6)); else if (f < 2.6) s.scale(X, Y, 0.55);
    if (d < 2.5 && worn < 0.66) s.set(X, Y, gold(d * 0.7)); else if (d < 4) s.scale(X, Y, 0.5);
  } });
  return s;
};
// a lamp of gold bars round amber glass, with a flame in it
const dwarfLamp = k => k.S((u, v, x, y) => {
  const e = Math.min(x, y, 63 - x, 63 - y), bar = Math.min(Math.abs(x - 21), Math.abs(x - 42)), dia = Math.abs(Math.abs(x - 31.5) + Math.abs(y - 31.5) - 24), q = Math.hypot((x - 31.5) / 20, (y - 33) / 26);
  const metal = t => mul(mix(hex(0x5e4418), hex(0xe2b24a), clamp(t)), 0.9 + k.F(u, v, 20, 20, 861, 3) * 0.25);
  if (e < 7) return metal(e < 1.5 ? 0.15 : e > 5.5 ? 0.2 : 0.75 - (x + y) / 400); if (dia < 2.2) return metal(0.8 - dia * 0.25); if (bar < 1.6) return metal(0.55 - bar * 0.2);
  return mix(hex(0xfff3c4), hex(0xe88a24), clamp(q * 0.95 + (k.F(u, v, 8, 8, 862, 3) - 0.5) * 0.3));
});
// carved, weathered wood for the totem
const totemWood = k => { const s = log(k); for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) { const c = s.get(x, y); s.set(x, y, mix(mul(c, 0.95), hex(0x9a5a34), 0.32)); if (y % 32 < 2) s.scale(x, y, 0.45); else if (y % 32 === 2) s.scale(x, y, 1.3); } return s; };

// ---- the deep dark (Oliver, 25 Dec 2026): the moon's rock, a burnt meteor, and the jungle under the hard stone ------
const moonRock = k => k.shade(rock(k, 840, 8, 11, 0.9, 0.6, 0.5), 2.6, (u, v, x, y, h) => {
  const c = mix(hex(0x3b3b3e), hex(0x6e6d70), clamp(0.42 + h * 0.6)), f = hash(x, y, 846);
  return f > 0.985 ? mul(c, 1.4) : f < 0.03 ? mul(c, 0.7) : c;
});
const meteor = k => k.shade(rock(k, 850, 11, 11, 1.2, 0.8, 0.7), 3.2, (u, v, x, y, h) => {
  const pit = k.W(u, v, 16, 16, 857), c = mix(hex(0x1b1614), hex(0x4a3b34), clamp(0.35 + h * 0.6));
  return mix(mul(c, 1 - smooth(0.5, 0.15, pit.d1) * 0.5), hex(0xc4562a), smooth(0.72, 0.9, k.F(u, v, 12, 12, 858, 4)) * 0.55);
});
// cushions of moss with small stars of leaves on them
const jungleMoss = k => {
  const g = k.H((u, v, x, y) => { const a = k.W(u, v, 10, 10, 860), b = k.W(u, v, 34, 34, 861); return (1 - a.d1) * 0.9 + (1 - b.d1) * 0.35 + k.F(u, v, 30, 30, 862, 4, 0.6) * 0.5 + hash(x, y, 863) * 0.12; });
  return k.shade(g, 3.4, (u, v, x, y, h) => { const c = mix(hex(0x142a20), hex(0x4f8d4a), clamp((h - 0.55) * 0.85)); return hash(x, y, 864) > 0.985 ? hex(0xa5d977) : mix(c, hex(0x2f6f73), smooth(0.55, 0.75, k.F(u, v, 7, 7, 865, 3)) * 0.45); });
};
const jungleLog = k => bark(k, 0x1f2220, 0x5c5a4c, 0x3f7a55), jungleLogTop = k => { const s = logTop(k); for (let i = 0; i < s.d.length; i += 3) { s.d[i] *= 0.62; s.d[i + 1] *= 0.72; s.d[i + 2] *= 0.7; } return s; };

// The game's own light and contrast darken things, so the dark materials are lifted a little (gamma, 1 = as painted).
const lift = { grass: 0.82, grassside: 0.86, dirt: 0.89, log: 0.82, logtop: 0.9, rubberlog: 0.85, planks: 0.8, softstone: 0.95, hardstone: 0.9, leaves: 0.93, berrybush: 0.93, iron: 0.9, tin: 0.5, silver: 0.55, platinum: 0.6, lithium: 0.65, tungsten: 0.8, iridium: 0.6, junglelog: 0.85, titanium: 0.6, nickel: 0.62, zinc: 0.8, sapphire: 0.85, fortstone: 0.85, fortplate: 0.8, dwarfstone: 0.85, dwarfcracked: 0.85, dwarfrune: 0.85, totem: 0.8 };
// Less difference between light and dark pixels, for ground that would look like noise up close (1 = as painted).
const calm = { grass: 0.8 };
// Greens a little greyer and warmer: the game makes colours stronger in the sun (1 = as painted, only where a pixel is green).
const earthy = { grass: 0.72, grassside: 0.72, leaves: 0.85, leaveslight: 0.85 };

const all = {
  // name: [blocks per side, painter]
  grass: [16, grassTop], stone: [16, stone], dirt: [8, dirt], grassside: [8, grassSide], softstone: [8, soft], hardstone: [8, hard],
  water: [8, water], log: [8, log], logtop: [4, logTop], rubberlog: [8, rubberLog], planks: [8, planks],
  leaves: [8, leaves(620, 0x1d2914, 0x3f5825, 0x7e9743)], leaveslight: [8, leaves(630, 0x2b3616, 0x5e7430, 0xacb956)], needles: [8, needles], rubberleaves: [8, rubberLeaves], berrybush: [1, berryBush],
  coal: [4, metal(570, 0x0c0c0e, 0x303238, 0x8f97a3)], iron: [4, metal(550, 0x3f1c12, 0xab5630, 0xe9b38c, 0x6b5a56)], copper: [4, metal(560, 0x7a3a12, 0xdf8538, 0xffd9a0, 0x4f9a85)],
  tin: [4, metal(700, 0x3e464c, 0xdbe3e6, 0xffffff, 0x8f9ba4)], zinc: [4, metal(710, 0x24505c, 0x74b4c0, 0xdff6fa, 0x3f7f8c)], nickel: [4, metal(720, 0x2f4a34, 0xb2d6a0, 0xf4ffe2, 0x6fa07a)],
  gold: [4, metal(730, 0x7a4c0c, 0xf0b63c, 0xfff2b0)], uranium: [4, metal(740, 0x35501a, 0x9acb4c, 0xe8ffb0, 0x5c7a2a)], bauxite: [4, metal(750, 0x74301a, 0xcf6a40, 0xf6cfae, 0xe2b48e)],
  cobaltine: [4, gem(760, 0x16305e, 0x5a8ee0, 0xd8e8ff)], ruby: [4, gem(770, 0x5a0c1e, 0xdc2c4c, 0xffc4cc)], sapphire: [4, gem(780, 0x101f66, 0x3a6cf0, 0xcfdcff)],
  titanium: [4, metal(790, 0x4b4a68, 0xc9cfe6, 0xffffff, 0x8f86d8)], diamond: [4, gem(795, 0x2f7f92, 0xb4f4ff, 0xffffff)],
  oilstone: [8, oil],
  lithium: [4, metal(870, 0x6a5a62, 0xf0dfe4, 0xffffff, 0xc98fa6)], silver: [4, metal(875, 0x4c545c, 0xe4ecf2, 0xffffff, 0x9fb4c4)], tungsten: [4, metal(880, 0x1d2622, 0x6f8a7c, 0xd8f0dc, 0xb08a3c)],
  platinum: [4, metal(885, 0x6c6a58, 0xf2efdc, 0xffffff, 0xb9c4c8)], lunite: [4, gem(890, 0x3a2a86, 0x9db4ff, 0xffffff)], helium: [4, gem(895, 0x7a5a1c, 0xffe28a, 0xfffbe0)], iridium: [4, metal(900, 0x3a3a52, 0xd8d4ff, 0xffffff, 0xe08fd0)],
  moonrock: [8, moonRock], meteor: [8, meteor], junglemoss: [8, jungleMoss], junglelog: [4, jungleLog], junglelogtop: [4, jungleLogTop], jungleleaves: [8, leaves(910, 0x0f2418, 0x2c6b45, 0x7cc267)], junglefern: [1, leaves(915, 0x173a22, 0x3c8a4a, 0x9ce07a)],
  fortstone: [8, fortStone], fortplate: [8, fortPlate], fortbanner: [4, fortBanner], fortbone: [4, fortBone], fortspike: [4, fortSpike], dwarfstone: [8, k => dwarfWork(k, false)], dwarfcracked: [8, k => dwarfWork(k, true)], dwarfrune: [4, dwarfRune], dwarflamp: [1, dwarfLamp], totem: [1, totemWood],
};
module.exports = { all, kit };
if (require.main === module) {
  fs.mkdirSync(out, { recursive: true });
  for (const name of process.argv[2] ? process.argv[2].split(',') : Object.keys(all)) { const [T, make] = all[name], s = make(kit(T)), g = lift[name], over = s instanceof Overlay ? 4 : 3; if (g) for (let i = 0; i < s.d.length; i++) if (over === 3 || i % 4 < 3) s.d[i] = 255 * Math.pow(clamp(s.d[i] / 255), g); const e = earthy[name]; if (e) for (let i = 0; i < s.d.length; i += 3) if (s.d[i + 1] > s.d[i]) { const l = s.d[i] * 0.3 + s.d[i + 1] * 0.59 + s.d[i + 2] * 0.11, tint = [1.04, 0.99, 0.94]; for (let k = 0; k < 3; k++) s.d[i + k] = (l + (s.d[i + k] - l) * e) * tint[k]; } const soft = calm[name]; if (soft) for (let k = 0; k < 3; k++) { let m = 0; for (let i = k; i < s.d.length; i += 3) m += s.d[i] * 3 / s.d.length; for (let i = k; i < s.d.length; i += 3) s.d[i] = m + (s.d[i] - m) * soft; } const b = png(s.w, s.w, s.d, over); fs.writeFileSync(path.join(out, name + '.bytes'), b); console.log(name, s.w, Math.round(b.length / 1024) + ' KB'); }
}
