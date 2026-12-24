// Makes the music for the film from nothing but arithmetic, so it is ours to use anywhere.
//   node music.mjs    writes assets/music.m4a (needs ffmpeg)
// 150 beats a minute, so a beat is 0.4 s and every cut in the film falls on one.
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { execFileSync } from "node:child_process";

const SR = 48000, LEN = 20 * SR, BEAT = 0.4, TAU = Math.PI * 2;
const bus = () => [new Float32Array(LEN), new Float32Array(LEN)];
const drums = bus(), music = bus(), wet = bus();
let seed = 7;
const noise = () => ((seed = (Math.imul(seed, 1664525) + 1013904223) | 0) / 2147483648);
const hz = (note) => 440 * 2 ** ((note - 69) / 12);
const clamp = (x, a, b) => Math.min(b, Math.max(a, x));

// Runs f(seconds since the start, 0..1 through it) and adds [left, right] to a bus
function play(to, start, seconds, f, send = 0) {
  const from = Math.round(start * SR), n = Math.min(Math.round(seconds * SR), LEN - from);
  for (let i = 0; i < n; i++) {
    const [l, r] = f(i / SR, i / n);
    to[0][from + i] += l; to[1][from + i] += r;
    if (send) { wet[0][from + i] += l * send; wet[1][from + i] += r * send; }
  }
}
// A saw wave without the harsh digital edge
function saw(freq, phase = 0) {
  let p = phase;
  return (bend = 1) => {
    const d = (freq * bend) / SR; p = (p + d) % 1;
    let v = 2 * p - 1;
    if (p < d) { const t = p / d; v -= t + t - t * t - 1; } else if (p > 1 - d) { const t = (p - 1) / d; v -= t * t + t + t + 1; }
    return v;
  };
}
// A filter that can move while it plays: low, band or high
function filter() {
  let a = 0, b = 0;
  return (x, cut, q = 0.8, kind = "low") => {
    const g = Math.tan((Math.PI * clamp(cut, 20, 20000)) / SR), k = 1 / q, v1 = (a + g * (x - b)) / (1 + g * (g + k)), v2 = b + g * v1;
    a = 2 * v1 - a; b = 2 * v2 - b;
    return kind === "low" ? v2 : kind === "band" ? v1 : x - k * v1 - v2;
  };
}

const kicks = [];
function kick(t, loud = 1) {
  kicks.push([t, loud]);
  let p = 0; const f = filter();
  play(drums, t, 0.36, (s) => {
    p += (46 + 190 * Math.exp(-s * 34)) / SR;
    const x = Math.tanh(2.4 * Math.sin(TAU * p) * Math.exp(-s * 9)) * 0.82 + f(noise(), 3500, 0.7, "high") * Math.exp(-s * 260) * 0.5;
    const y = x * loud * Math.min(1, (0.36 - s) * 60); return [y, y];
  });
}
function clap(t, loud = 1) {
  const l = filter(), r = filter();
  play(drums, t, 0.3, (s) => {
    const e = (s < 0.03 ? Math.exp(-(s % 0.01) * 200) : Math.exp(-(s - 0.03) * 19)) * loud * 1.1;
    return [l(noise(), 1750, 1.1, "band") * e, r(noise(), 1900, 1.1, "band") * e];
  }, 0.3);
}
function snare(t, loud, pitch) {
  let p = 0; const f = filter();
  play(drums, t, 0.13, (s) => { p += (pitch * (1 + Math.exp(-s * 60))) / SR; const y = (Math.sin(TAU * p) * 0.4 * Math.exp(-s * 34) + f(noise(), 2400, 0.8, "band") * Math.exp(-s * 26)) * loud; return [y, y]; }, 0.12);
}
function hat(t, loud, open = false, pan = 0) {
  const f = filter();
  play(drums, t, open ? 0.2 : 0.06, (s) => { const y = f(noise(), 8200, 0.8, "high") * Math.exp(-s * (open ? 17 : 75)) * loud; return [y * (1 - pan), y * (1 + pan)]; });
}
// The hits everything stops for
function crash(t, loud = 1, long = 1.6) {
  const l = filter(), r = filter(); let p = 0;
  play(drums, t, long, (s, u) => {
    const e = Math.exp((-s * 4.2) / long) * loud * 0.3 * (1 - u);
    p += (38 + 60 * Math.exp(-s * 9)) / SR;
    const boom = Math.sin(TAU * p) * Math.exp(-s * 4) * loud * 0.42 * (1 - u);
    return [l(noise(), 4200, 0.6, "high") * e + boom, r(noise(), 4700, 0.6, "high") * e + boom];
  }, 0.25);
}
function stab(t, notes, seconds, loud = 1, bright = 6500, decay = 5) {
  const L = [], R = [];
  notes.forEach((n, i) => [-0.17, -0.1, -0.04, 0, 0.05, 0.11, 0.16].forEach((d, j) => ((i + j) % 2 ? L : R).push(saw(hz(n + d), (i * 0.37 + j * 0.61) % 1))));
  const a = filter(), b = filter(), g = (loud * 0.62) / Math.sqrt(L.length + R.length);
  play(music, t, seconds, (s, u) => {
    const cut = 350 + bright * Math.exp(-s * decay), e = Math.min(1, s * 300) * Math.min(1, (1 - u) * 14) * g;
    let l = 0, r = 0; for (const o of L) l += o(); for (const o of R) r += o();
    const x = a(l, cut, 0.9) * e, y = b(r, cut, 0.9) * e; return [x * 1.25 + y * 0.5, y * 1.25 + x * 0.5];
  }, 0.3);
}
function bass(t, note, seconds, loud = 1, growl = 1, wobble = 0) {
  const one = saw(hz(note)), two = saw(hz(note + 0.12), 0.3), up = saw(hz(note + 12.06), 0.6), f = filter(); let p = 0;
  play(music, t, seconds, (s, u) => {
    p += hz(note) / SR;
    const move = wobble ? 0.5 - 0.5 * Math.cos((TAU * s) / wobble) : Math.exp(-s * 9);
    const x = Math.tanh(3 * f((one() + two()) * 0.4 + up() * 0.35, 140 + 2600 * growl * move, 2.2));
    const y = (x * 0.34 + Math.sin(TAU * p) * 0.4) * loud * Math.min(1, s * 250) * Math.min(1, (1 - u) * seconds * 90); return [y, y];
  });
}
function pluck(t, note, loud = 1, pan = 0) {
  const a = saw(hz(note)), b = saw(hz(note + 0.09), 0.5), f = filter();
  const once = (when, g, side) => play(music, when, 0.3, (s) => { const y = f((a() + b()) * 0.5, 500 + 7000 * Math.exp(-s * 15), 1.6) * Math.exp(-s * 10) * Math.min(1, s * 400) * g; return [y * (1 - side), y * (1 + side)]; }, 0.35);
  once(t, loud * 0.42, pan); once(t + BEAT * 0.75, loud * 0.15, -pan * 2);
}
function riser(t, seconds, loud = 1, low = 53) {
  const l = filter(), r = filter(), f = filter(), a = saw(hz(low)), b = saw(hz(low + 0.2), 0.4);
  play(music, t, seconds, (s, u) => {
    const e = u * u * loud, cut = 400 + 9000 * u * u, tone = f(a(2 ** (u * 2)) + b(2 ** (u * 2)), 300 + 5000 * u, 1.2) * e * 0.14;
    return [l(noise(), cut, 1.4, "band") * e * 0.5 + tone, r(noise(), cut * 1.06, 1.4, "band") * e * 0.5 + tone];
  }, 0.2);
}

const Fm = [65, 68, 72, 77], Db = [65, 68, 73, 77], Ab = [63, 68, 72, 75], Eb = [63, 67, 70, 75];

// 0 to 3.2: tapping Allow, faster and faster
for (let i = 0; i < 13; i++) bass(i * 0.2, 29, 0.17, 0.62, 0.12 + i * 0.05);
for (let i = 0; i < 6; i++) hat(0.2 + i * 0.4, 0.22);
kick(0); crash(0, 0.4, 0.9);
[0.8, 1.4, 1.8, 2].forEach((t, i) => { kick(t, 0.95); clap(t, 0.7); stab(t, Fm.map((n) => n + [0, 1, 3, 5][i]), 0.24, 0.85, 4500 + i * 900, 9); });
for (let i = 0; i < 20; i++) snare(2.1 + i * 0.05, 0.22 + i * 0.026, 180 + i * 13);
riser(1.4, 1.7, 0.9);
// 3.2 to 5.2: you forgot, they didn't
crash(3.2, 1.1, 1.3); kick(3.2, 1.1); stab(3.2, Fm.concat(53), 0.9, 1.1, 7000, 3.4); bass(3.2, 29, 0.85, 0.9, 0.7);
kick(3.4, 0.6); hat(3.8, 0.2); hat(4, 0.24, true); snare(4.2, 0.35, 190); snare(4.3, 0.45, 210);
crash(4.4, 1, 1); kick(4.4, 1.1); clap(4.4); stab(4.4, Db.concat(49), 0.6, 1.1, 8000, 4); bass(4.4, 25, 0.62, 0.95, 1, 0.2);
[0, 1, 2, 3].forEach((i) => snare(5 + i * 0.05, 0.4 + i * 0.12, 220 + i * 25));
// 5.2 to 8.8: three apps, three beats each
[[5.2, Fm, 29], [6.4, Db, 25], [7.6, Eb, 27]].forEach(([t, chord, root], k) => {
  crash(t, 0.55, 0.7); stab(t, chord.concat(chord[0] - 12), 0.36, 1, 7000, 6);
  for (let b = 0; b < 3; b++) {
    if (k < 2 || b < 2) { kick(t + b * BEAT); hat(t + b * BEAT + 0.2, 0.36, true, 0.2); }
    bass(t + b * BEAT + 0.1, root, 0.09, 0.8, 0.8); bass(t + b * BEAT + 0.2, root + (b === 2 ? 12 : 0), 0.18, 0.85, 1);
    [0, 0.1, 0.3].forEach((d) => hat(t + b * BEAT + d, 0.15, false, -0.3));
  }
  clap(t + BEAT, 0.9);
  [0.4, 0.7, 0.9, 1].forEach((d, i) => pluck(t + d, chord[(i + 1) % 4] + 12, 0.7, i % 2 ? 0.3 : -0.3));
});
[0, 1, 2, 3].forEach((i) => snare(8.4 + i * 0.05, 0.3 + i * 0.1, 200));
// 8.8 to 11.2: the eye opens and everything holds its breath
crash(8.8, 0.8, 1.6); kick(8.8, 0.9); stab(8.8, [53, 60, 65, 68], 2.2, 0.55, 1400, 0.9); stab(9.2, Fm.map((n) => n + 12), 0.7, 0.55, 5200, 4); kick(9.2, 0.7);
[9.6, 9.8, 10].forEach((t, i) => { kick(t, 0.7); clap(t, 0.5); pluck(t, [77, 80, 84][i], 1); });
riser(9.4, 1.72, 1.25, 41);
for (let i = 0; i < 16; i++) snare(10.2 + (i < 8 ? i * 0.075 : 0.6 + (i - 8) * 0.0375), 0.2 + i * 0.035, 170 + i * 18);
// 11.2 to 17.6: the drop
crash(11.2, 1.3, 2);
[[11.2, Fm, 29], [12.8, Db, 25], [14.4, Ab, 32], [16, Eb, 27]].forEach(([t, chord, root], k) => {
  if (k) crash(t, 0.6, 1);
  for (let b = 0; b < 4; b++) {
    kick(t + b * BEAT, 1.05); if (b % 2) clap(t + b * BEAT, 1.05);
    hat(t + b * BEAT + 0.2, 0.42, true, 0.2);
    [0, 0.1, 0.3].forEach((d) => hat(t + b * BEAT + d, 0.17, false, -0.3));
  }
  [0, 0.3, 0.6, 1, 1.3].forEach((d, i) => stab(t + d, chord.concat(chord[0] - 12, chord[1] + 12), i === 2 ? 0.34 : 0.24, 1.05, 7800, 6));
  [[0.1, 0.09, 0], [0.2, 0.18, 0], [0.5, 0.09, 12], [0.6, 0.19, 0], [0.9, 0.09, 0], [1, 0.18, 0], [1.2, 0.39, 0]].forEach(([d, len, up]) => bass(t + d, root + up, len, 1, 1.1, len > 0.3 ? 0.1 : 0));
  [0, 2, 1, 3, 2, 3, 1, 2].forEach((n, i) => pluck(t + i * 0.2, chord[n] + 12, 0.8, i % 2 ? 0.35 : -0.35));
});
[0, 1, 2, 3, 4, 5, 6, 7].forEach((i) => snare(17.2 + i * 0.05, 0.25 + i * 0.07, 190 + i * 20));
// 17.6: the name, and out
crash(17.6, 1.3, 2.3); kick(17.6, 1.2); stab(17.6, Fm.concat(53, 84), 2.2, 1.15, 7500, 1.7); bass(17.6, 29, 1.5, 0.9, 0.5);
[0.4, 0.6, 0.8].forEach((d, i) => pluck(17.6 + d, [84, 87, 89][i], 0.8 - i * 0.15, i % 2 ? 0.3 : -0.3));

// The music ducks under every kick, which is what makes it pump
const duck = new Float32Array(LEN).fill(1);
for (const [t, loud] of kicks) for (let i = 0; i < 0.24 * SR; i++) { const at = Math.round(t * SR) + i; if (at < LEN) duck[at] = Math.min(duck[at], 1 - 0.72 * Math.min(1, loud) * (1 - (i / (0.24 * SR)) ** 0.7)); }
// A room for the sends
function room(x, sizes) {
  const y = new Float32Array(LEN);
  for (const size of sizes) { const line = new Float32Array(size); let at = 0, low = 0; for (let i = 0; i < LEN; i++) { const out = line[at]; low += (out - low) * 0.45; line[at] = x[i] + low * 0.8; y[i] += out * 0.22; at = (at + 1) % size; } }
  for (const size of [1051, 337]) { const line = new Float32Array(size); let at = 0; for (let i = 0; i < LEN; i++) { const out = line[at], v = y[i] + out * 0.6; line[at] = v; y[i] = out - v * 0.6; at = (at + 1) % size; } }
  return y;
}
const space = [room(wet[0], [2473, 2767, 3217, 3571]), room(wet[1], [2539, 2843, 3137, 3673])];
const mix = [0, 1].map((c) => {
  const clean = filter(), out = new Float32Array(LEN);
  for (let i = 0; i < LEN; i++) {
    // A breath of silence before the two big hits
    const t = i / SR, gap = (t > 3.12 && t < 3.2) || (t > 11.12 && t < 11.2) ? 0 : 1;
    // Quieter while the eye opens, so the drop has somewhere to come from
    const level = t < 3.2 ? 0.55 + 0.25 * (t / 3.2) : t < 8.8 ? 0.86 : t < 11.2 ? 0.42 + 0.3 * ((t - 8.8) / 2.4) : 1.12;
    out[i] = level * Math.tanh(1.15 * clean(drums[c][i] * 0.8 + (music[c][i] + space[c][i] * 0.5) * duck[i], 28, 0.7, "high")) * gap * Math.min(1, (20 - t) / 0.5);
  }
  return out;
});
const wav = Buffer.alloc(44 + LEN * 4);
wav.write("RIFF", 0); wav.writeUInt32LE(36 + LEN * 4, 4); wav.write("WAVEfmt ", 8); wav.writeUInt32LE(16, 16); wav.writeUInt16LE(1, 20); wav.writeUInt16LE(2, 22);
wav.writeUInt32LE(SR, 24); wav.writeUInt32LE(SR * 4, 28); wav.writeUInt16LE(4, 32); wav.writeUInt16LE(16, 34); wav.write("data", 36); wav.writeUInt32LE(LEN * 4, 40);
for (let i = 0; i < LEN; i++) for (const c of [0, 1]) wav.writeInt16LE(Math.round(clamp(mix[c][i] * 0.85, -1, 1) * 32767), 44 + i * 4 + c * 2);
const file = path.join(os.tmpdir(), "shushit-music.wav");
fs.writeFileSync(file, wav);
// Brings it to about -14 LUFS, as loud as other videos online
execFileSync("ffmpeg", ["-loglevel", "error", "-y", "-i", file, "-af", "volume=-5.7dB", "-c:a", "aac", "-b:a", "192k", path.join(import.meta.dirname, "assets", "music.m4a")]);
fs.rmSync(file);