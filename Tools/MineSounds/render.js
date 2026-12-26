// The sounds of mining: node Tools/MineSounds/render.js [out folder]
// Hit and break for stone, soft stone and worked wood (planks, crates, wooden pieces), the dull clink of the wrong tool and the knock of a bare hand.
// Logs keep their own chopping sounds (Sound/Wood), rain and everything else is not touched. Every sound is worked out here,
// nothing is recorded. Players hear these thousands of times: short, soft at the front, nothing shrill above 7 kHz.
const fs = require('fs'), path = require('path');
const RATE = 32000, OUT = process.argv[2] || path.join(__dirname, '../../Assets/Resources/Sound');

let state = 1;
const seed = n => { state = (n * 2654435761) >>> 0 || 1; };
const rnd = () => { state = (state + 0x6D2B79F5) >>> 0; let t = Math.imul(state ^ state >>> 15, 1 | state); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
const between = (a, b) => a + (b - a) * rnd();
const blank = sec => new Float64Array(Math.round(sec * RATE));

function filter(x, type, hz, q = .707) {   // the usual second order filters
    const w = 2 * Math.PI * hz / RATE, c = Math.cos(w), al = Math.sin(w) / (2 * q); let b0, b1, b2;
    if (type === 'low') { b1 = 1 - c; b0 = b2 = b1 / 2; } else if (type === 'high') { b1 = -(1 + c); b0 = b2 = -b1 / 2; } else { b0 = al; b1 = 0; b2 = -al; }
    const a0 = 1 + al, a1 = -2 * c, a2 = 1 - al, y = new Float64Array(x.length); let x1 = 0, x2 = 0, y1 = 0, y2 = 0;
    for (let i = 0; i < x.length; i++) { const v = (b0 * x[i] + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0; x2 = x1; x1 = x[i]; y2 = y1; y1 = v; y[i] = v; }
    return y;
}
const add = (x, layer, at = 0, gain = 1) => { const s = Math.round(at * RATE); for (let i = 0; i < layer.length && s + i < x.length; i++) x[s + i] += layer[i] * gain; };

/** Something that rings: tones [hz, loudness, seconds until it has faded]. */
function ring(tones, detune = .02) {
    const x = blank(Math.max(...tones.map(t => t[2])) * 3 + .01);
    for (const [hz, loud, fade] of tones) { const f = hz * between(1 - detune, 1 + detune), l = loud * between(.8, 1.15); for (let i = 0; i < x.length; i++) { const t = i / RATE; x[i] += Math.sin(2 * Math.PI * f * t) * l * Math.exp(-t * 2.3 / fade) * Math.min(1, t / .0014); } }
    return x;
}
/** A puff of noise between two pitches. */
function puff(lo, hi, rise, fade) {
    let x = blank(rise + fade * 3); for (let i = 0; i < x.length; i++) x[i] = rnd() * 2 - 1;
    x = filter(filter(x, 'high', lo), 'low', hi); for (let i = 0; i < x.length; i++) { const t = i / RATE; x[i] *= t < rise ? t / rise : Math.exp(-(t - rise) * 2.6 / fade); }
    return x;
}
/** Grit: many tiny grains, fewer and softer towards the end. */
function grit(x, from, span, count, lo, hi, gain) { for (let i = 0; i < count; i++) { const u = Math.pow(rnd(), 1.7); add(x, puff(lo * between(.8, 1.25), hi * between(.8, 1.2), .0006, between(.004, .013)), from + u * span, gain * (1 - .75 * u) * between(.4, 1)); } }

function finish(x, energy, top = 7000) {
    let most = 0; for (const v of x) most = Math.max(most, Math.abs(v)); for (let i = 0; i < x.length; i++) x[i] = Math.tanh(x[i] / most * 2.1);   // rounds the first peak off, so it is felt and not a click
    x = filter(filter(x, 'high', 70), 'low', top);
    const dry = Float64Array.from(x); for (const [d, g] of [[.011, .10], [.019, .07], [.031, .045]]) add(x, filter(dry, 'low', 2600), d, g);   // a hint of the rock around you
    let e = 0; for (const v of x) e += v * v; let k = energy / Math.sqrt(e / RATE), peak = 0; for (const v of x) peak = Math.max(peak, Math.abs(v * k)); if (peak > .72) k *= .72 / peak;
    const tail = Math.round(.03 * RATE), y = new Float64Array(x.length); for (let i = 0; i < x.length; i++) y[i] = x[i] * k * Math.min(1, (x.length - i) / tail);
    return y;
}
function save(name, x) {
    const b = Buffer.alloc(44 + x.length * 2); b.write('RIFF', 0); b.writeUInt32LE(36 + x.length * 2, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22);
    b.writeUInt32LE(RATE, 24); b.writeUInt32LE(RATE * 2, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(x.length * 2, 40);
    for (let i = 0; i < x.length; i++) b.writeInt16LE(Math.max(-32768, Math.min(32767, Math.round(x[i] * 32767))), 44 + i * 2);
    const f = path.join(OUT, name + '.wav'); fs.mkdirSync(path.dirname(f), { recursive: true }); fs.writeFileSync(f, b);
}

// ---- rock: a dry tick, a short knock behind it, a little grit ----
function rockHit(soft) {
    const x = blank(.30), m = soft ? .80 : 1;
    add(x, puff(soft ? 900 : 1500, soft ? 3600 : 5600, .0016, .022), 0, .95);
    add(x, ring([[1240 * m, .55, .042], [2130 * m, .50, .034], [3370 * m, soft ? .14 : .30, .024]], .05), 0, 1);
    add(x, ring([[238 * (soft ? .86 : 1), .85, .060], [410 * m, .45, .045]], .06), .0004, soft ? .27 : .24);
    grit(x, .014, soft ? .13 : .10, soft ? 13 : 9, soft ? 700 : 1500, soft ? 3000 : 5200, soft ? .30 : .26);
    return finish(x, soft ? .026 : .024, soft ? 5200 : 6800);
}
// ---- rock gives way: a crack, a low push, and pieces that tumble ----
function rockBreak(soft) {
    const x = blank(.62), m = soft ? .80 : 1;
    add(x, puff(soft ? 600 : 1000, soft ? 3400 : 5200, .0014, .055), 0, 1.5);
    add(x, ring([[118, 1, .11], [203, .7, .085], [335, .35, .06]], .06), 0, soft ? .32 : .34);
    add(x, ring([[930 * m, .4, .05], [1610 * m, .35, .04]], .06), 0, .8);
    let at = between(.045, .06); const n = soft ? 5 : 6;
    for (let i = 0; i < n; i++) {
        const s = 1 - i / (n + 1.5), p = between(.8, 1.35);
        add(x, ring([[760 * m * p, .6, .034], [1420 * m * p, .5, .026], [2380 * m * p, soft ? .1 : .28, .016]], .08), at, .62 * s * s);
        add(x, puff(700 * m, 3600 * m, .0008, .014), at, .42 * s * s);
        at += between(.028, .062) * (1 + i * .16);
    }
    grit(x, .03, .34, soft ? 34 : 26, soft ? 500 : 1000, soft ? 2600 : 4600, .24);
    return finish(x, soft ? .042 : .040, soft ? 5000 : 6400);
}
// ---- a board: hollow, with a clear note, no grit ----
function boardHit() {
    const x = blank(.30), f = between(.93, 1.08);
    add(x, puff(800, 3000, .0014, .012), 0, .40);
    add(x, ring([[415 * f, .70, .075], [702 * f, .80, .066], [1130 * f, .62, .050], [1710 * f, .26, .032]], .012), 0, 1);
    add(x, ring([[178 * f, .4, .050]], .02), 0, .40);
    return finish(x, .031, 4600);
}
// ---- a board breaks: it splinters, then two ends knock together ----
function boardBreak() {
    const x = blank(.62); let at = 0; const n = 4 + Math.floor(rnd() * 3);
    for (let i = 0; i < n; i++) { add(x, puff(between(900, 1500), between(3200, 5200), .0009, between(.012, .026)), at, between(1.1, 1.9) * (1 - i * .08)); at += between(.009, .024); }
    add(x, ring([[330, .8, .10], [560, .8, .085], [930, .55, .05]], .05), .002, .62);
    for (const t of [between(.11, .14), between(.19, .24), between(.29, .34)]) { const p = between(.95, 1.4), g = .52 * Math.exp(-t * 3.2); add(x, ring([[430 * p, .8, .06], [735 * p, .6, .045], [1180 * p, .3, .03]], .02), t, g); add(x, puff(800, 2400, .001, .008), t, g * .5); }
    grit(x, .02, .16, 12, 1300, 4200, .24);
    return finish(x, .042, 5600);
}
// ---- the wrong tool: metal that does not bite. Damped at once, no ring, no grit ----
function clink() {
    const x = blank(.26), f = between(.95, 1.06);
    add(x, ring([[1180 * f, .55, .050], [1873 * f, .5, .042], [2741 * f, .24, .028], [3890 * f, .07, .016]], .006), 0, 1);
    add(x, ring([[196, .8, .045], [310, .4, .035]], .04), 0, .40);
    return finish(x, .016, 4200);
}

// ---- a bare hand on rock: nothing but a dull knock ----
function knock() {
    const x = blank(.22);
    add(x, ring([[158, .9, .045], [262, .55, .034], [430, .2, .022]], .06), 0, 1);
    add(x, puff(300, 1300, .002, .014), 0, .35);
    return finish(x, .020, 1800);
}

const sets = [['Stone/Hit', () => rockHit(false)], ['Stone/Break', () => rockBreak(false)], ['SoftStone/Hit', () => rockHit(true)], ['SoftStone/Break', () => rockBreak(true)],
    ['Planks/Hit', boardHit], ['Planks/Break', boardBreak], ['Events/Clink', clink], ['Events/Knock', knock]];
sets.forEach(([name, make], k) => { for (let v = 0; v < 4; v++) { seed(9001 + k * 97 + v * 13); save(name + v, make()); } });
console.log('rendered ' + sets.length * 4 + ' sounds into ' + OUT);
