import { stage, along, ease, clamp, reduced } from "../stage.js";
import { page } from "../page.js";
import { demo } from "../demo.js";
import { MORE_NAMES } from "../names.js";
import { windows } from "../windows.js";
import { asks } from "../asks.js";
import { glide } from "../glide.js";
import { aperture } from "../scenes/aperture.js";
import { barrel } from "../scenes/barrel.js";
const $ = (s) => document.querySelector(s), all = (s) => [...document.querySelectorAll(s)];

// Each label hangs from its part of the open lens
const spots = all(".spots li"), parts = [[1, 0.4, 1], [3, 0.1, -1], [4, -0.2, 1], [6, -1.2, -1]];
const first = stage($("#lens"), {
  make: aperture, at: along([[0, 0], [0.06, 0.02], [0.24, 0.35], [0.4, 0.4], [0.6, 0.58], [0.88, 0.83], [1, 0.85]]),
  each(x, s) {
    s.hold.style.setProperty("--open", ease(0.86, 1, x) * 76 + "%");
    if (x > 0.2 && x < 0.46 && s.scene && innerWidth > innerHeight) spots.forEach((el, i) => {
      const [layer, z, up] = parts[i], [px, py] = s.scene.at(layer, 0, up * 1.55, z), drop = innerHeight * (up > 0 ? 0.13 : 0.12) + (i > 1 ? innerHeight * 0.05 : 0), tall = el.offsetHeight;
      el.style.setProperty("--drop", drop + tall + "px");
      el.style.transform = "translate(" + Math.min(px, innerWidth - el.offsetWidth - 20) + "px," + (up > 0 ? py - drop - tall : py + drop) + "px)";
    });
    $(".top").classList.toggle("on-light", x > 0.985);
  },
});

// Each scene comes out of the dark and goes back into it while it holds still, and its neighbours overlap it, so none of them ends in an edge
const show = (s, value) => s.hold.style.setProperty("--show", value);
// The light page closes the way it opened: a round hole grows in it, with the wheels behind
let light = false;
const wheels = $("#barrel");
document.fonts.load("60px Outfit").finally(() => stage(wheels, {
  make: (c) => barrel(c, MORE_NAMES), at: (x) => x,
  each(x, s) {
    const r = s.rode, half = Math.hypot(innerWidth, innerHeight) / 2 + 40, start = innerHeight * 0.46, a = clamp((r - 0.42) / 0.58), b = clamp((r - 1) / 0.6);
    const hole = r < 1 ? a * a * start : start + (half - start) * b * (2 - b);
    s.hold.style.setProperty("--hole", hole + "px");
    light = b < 0.9 && wheels.getBoundingClientRect().top < 44;
    show(s, 1 - ease(0.68, 0.87, x));
  },
}));
stage($("#shut"), { make: aperture, at: along([[0, 0.845], [0.55, 0.788], [1, 0.782]]), each: (x, s) => show(s, ease(0, 0.3, x) * (1 - ease(0.76, 0.99, x))) });
stage($("#end"), { make: aperture, at: along([[0, 0.37], [0.8, 0.03], [1, 0]]), each: (x, s) => show(s, ease(0, 0.42, x)) });
demo(); asks($("#questions")); glide();

// The cases slide past sideways as you scroll down
const past = $(".past"), reel = $(".reel");
let at = -1, busy = false;
const roll = () => {
  busy = false; if (innerWidth <= 860) { at = -1; return; }
  const b = past.getBoundingClientRect(), goal = clamp(-b.top / (b.height - innerHeight));
  at = at < 0 || reduced() || Math.abs(goal - at) < 0.0003 ? goal : at + (goal - at) * 0.14;
  reel.style.transform = "translateX(" + -at * Math.max(0, reel.scrollWidth - innerWidth) + "px)";
  if (at !== goal) nudge();
};
const nudge = () => { if (!busy) { busy = true; requestAnimationFrame(roll); } };
addEventListener("scroll", nudge, { passive: true }); addEventListener("resize", nudge); roll();
reel.addEventListener("focusin", (e) => { if (innerWidth <= 860) return; const i = [...reel.children].indexOf(e.target.closest("li")), b = past.getBoundingClientRect(); scrollTo({ top: scrollY + b.top + (b.height - innerHeight) * (i / 3) }); });
page(first, { open: windows, light: () => light });
