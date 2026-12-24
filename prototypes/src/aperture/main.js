import { stage, along, ease, clamp, reduced } from "../stage.js";
import { page } from "../page.js";
import { demo } from "../demo.js";
import { NAMES } from "../data.js";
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
document.fonts.load("104px Outfit").finally(() => stage($("#barrel"), { make: (c) => barrel(c, NAMES), at: (x) => x }));
stage($("#shut"), { make: aperture, at: along([[0, 0.845], [0.55, 0.788], [1, 0.782]]) });
stage($("#end"), { make: aperture, at: along([[0, 0.37], [0.8, 0.03], [1, 0]]) });
demo();

// The cases slide past sideways as you scroll down
const past = $(".past"), reel = $(".reel");
const roll = () => { if (innerWidth <= 860) return; const b = past.getBoundingClientRect(), x = clamp(-b.top / (b.height - innerHeight)); reel.style.transform = "translateX(" + -x * Math.max(0, reel.scrollWidth - innerWidth) + "px)"; };
addEventListener("scroll", roll, { passive: true }); addEventListener("resize", roll); roll();
reel.addEventListener("focusin", (e) => { if (innerWidth <= 860) return; const i = [...reel.children].indexOf(e.target.closest("li")), b = past.getBoundingClientRect(); scrollTo({ top: scrollY + b.top + (b.height - innerHeight) * (i / 3) }); });
page(first);
