import { stage, along, ease, clamp, reduced, pointer } from "../stage.js";
import { page } from "../page.js";
import { demo } from "../demo.js";
import { MORE_NAMES } from "../names.js";
import { wake, coming } from "../wake.js";
import { eye, draw } from "../eye.js";
import { asks } from "../asks.js";
import { glide } from "../glide.js";
import { aperture } from "../scenes/aperture.js";
import { barrel } from "../scenes/barrel.js";
const $ = (s) => document.querySelector(s), all = (s) => [...document.querySelectorAll(s)];

// Each label hangs from its part of the open lens
const spots = all(".spots li"), parts = [[1, 0.4, 1], [3, 0.1, -1], [4, -0.2, 1], [6, -1.2, -1]];
// At first the lens is in the dark, and only what the light falls on can be seen. The light follows the pointer, or wanders
// While the page opens, it stays on the lens
let led = 0;
function light(s) {
  const t = s.time, tall = innerHeight >= innerWidth; led += ((pointer.used ? 1 : 0) - led) * 0.05;
  const wx = (tall ? 50 : 66) + (tall ? 26 : 15) * Math.sin(t * 0.55 + 2.2), wy = (tall ? 48 : 44) + 20 * Math.cos(t * 0.41 + 0.4);
  const k = coming.at, x = wx + ((pointer.x / 2 + 0.5) * 100 - wx) * led, y = wy + ((pointer.y / 2 + 0.5) * 100 - wy) * led;
  s.hold.style.setProperty("--lx", 50 + (x - 50) * k + "%"); s.hold.style.setProperty("--ly", 50 + (y - 50) * k + "%");
}
const first = stage($("#lens"), {
  make: aperture, at: along([[0, 0], [0.06, 0.02], [0.24, 0.35], [0.4, 0.4], [0.6, 0.58], [0.88, 0.83], [1, 0.85]]),
  each(x, s) {
    s.hold.style.setProperty("--dark", 1 - ease(0.03, 0.2, x));
    if (x < 0.22) light(s);
    s.hold.style.setProperty("--open", ease(0.86, 1, x) * 76 + "%");
    if (x > 0.2 && x < 0.46 && s.scene && innerWidth > innerHeight) spots.forEach((el, i) => {
      const [layer, z, up] = parts[i], [px, py] = s.scene.at(layer, 0, up * 1.55, z), drop = innerHeight * (up > 0 ? 0.13 : 0.12) + (i > 1 ? innerHeight * 0.05 : 0), tall = el.offsetHeight;
      el.style.setProperty("--drop", drop + tall + "px");
      el.style.transform = "translate(" + Math.min(px, innerWidth - el.offsetWidth - 20) + "px," + (up > 0 ? py - drop - tall : py + drop) + "px)";
    });
    $(".top").classList.toggle("on-light", x > 0.985); $(".top").classList.toggle("early", x < 0.05);
  },
});

// Each scene comes out of the dark and goes back into it while it holds still, and its neighbours overlap it, so none of them ends in an edge
const show = (s, value) => s.hold.style.setProperty("--show", value);
// The light page closes the way it opened: a round hole grows in it, with the wheels behind
let pale = false;
const wheels = $("#barrel");
document.fonts.load("60px Outfit").finally(() => stage(wheels, {
  make: (c) => barrel(c, MORE_NAMES), at: (x) => x, early: true,
  each(x, s) {
    const r = s.rode, half = Math.hypot(innerWidth, innerHeight) / 2 + 40, start = innerHeight * 0.46, a = clamp((r - 0.42) / 0.58), b = clamp((r - 1) / 0.6);
    const hole = r < 1 ? a * a * start : start + (half - start) * b * (2 - b);
    s.hold.style.setProperty("--hole", hole + "px");
    pale = b < 0.9 && wheels.getBoundingClientRect().top < 44;
    show(s, 1 - (innerWidth <= 860 ? ease(0.56, 0.74, x) : ease(0.68, 0.87, x)));
  },
}));
// The iris takes about two screens of scrolling to shut
stage($("#shut"), { make: aperture, at: along([[0, 0.665], [0.27, 0.722], [0.53, 0.774], [0.62, 0.79], [1, 0.796]]), each: (x, s) => show(s, ease(0.05, 0.18, x) * (1 - 0.6 * ease(0.53, 0.64, x)) * (1 - ease(0.88, 1, x))) });

// The end: the lens is the iris of an eye that watches the pointer. It shuts, and what's left is the logo
const lids = $(".lids"), box = $("#end .hold");
function gaze(x) {
  const w = box.clientWidth, h = box.clientHeight, wide = w > h, open = 1 - ease(0.464, 0.786, x), rest = ease(0.707, 0.893, x), mix = (a, b) => a + (b - a) * rest;
  const tall = wide ? mix(Math.min(h * 0.31, w * 0.2), h * 0.17) : mix(w * 0.36, w * 0.2);
  return { open, y: h * mix(wide ? 0.47 : 0.42, wide ? 0.21 : 0.2), half: wide ? mix(w * 0.42, w * 0.25) : mix(w * 0.47, w * 0.36), up: tall, down: tall, r: tall * 1.16, lid: Math.max(4, Math.min(w, h) * (0.004 + 0.013 * (1 - open))), lash: Math.min(w, h) * 0.075 * ease(0.42, 0, open) };
}
stage($("#end"), { make: aperture, at: gaze, each(x, s) { show(s, ease(0.2, 0.85, s.rode)); draw(lids, eye({ ...gaze(x), x: box.clientWidth / 2 })); } });
demo(); asks($("#questions")); glide();

// One company at a time: its eye opens while you read about it, and shuts as you move on
const past = $(".past"), pinned = $(".past-hold"), cases = all(".case").map((el) => ({ el, lids: el.querySelector(".peek g"), open: -1 }));
const PEEK = { half: 50, up: 27, down: 27, lid: 5 };
let at = -1, busy = false;
const narrow = () => innerWidth <= 860;
const visit = () => {
  busy = false;
  const b = past.getBoundingClientRect(), goal = clamp(-b.top / Math.max(1, b.height - innerHeight));
  at = at < 0 || reduced() || Math.abs(goal - at) < 0.0003 ? goal : at + (goal - at) * 0.16;
  const now = Math.min(cases.length - 1, Math.floor(at * cases.length)), k = at * cases.length - now;
  cases.forEach((c, i) => {
    let open;
    if (narrow()) { const r = c.el.getBoundingClientRect(); open = 1 - ease(0.22, 0.46, Math.abs((r.top + r.height * 0.3) / innerHeight - 0.45)); }
    else open = i !== now ? 0 : (i ? ease(0, 0.2, k) : 1) * (i < cases.length - 1 ? 1 - ease(0.84, 1, k) : 1);
    c.el.classList.toggle("now", narrow() || i === now);
    if (Math.abs(open - c.open) > 0.002) { c.open = open; draw(c.lids, eye({ ...PEEK, open, lash: 14 * ease(0.5, 0, open) })); }
  });
  pinned.style.opacity = narrow() ? 1 : 1 - ease(0.05, 0.6, (innerHeight - b.bottom) / innerHeight);
  if (at !== goal) nudge();
};
const nudge = () => { if (!busy) { busy = true; requestAnimationFrame(visit); } };
addEventListener("scroll", nudge, { passive: true }); addEventListener("resize", nudge); visit();
past.addEventListener("focusin", (e) => { if (narrow()) return; const i = cases.findIndex((c) => c.el.contains(e.target)), b = past.getBoundingClientRect(); if (i >= 0) scrollTo({ top: scrollY + b.top + (b.height - innerHeight) * ((i + 0.5) / cases.length) }); });
page(first, { open: wake, light: () => pale });
