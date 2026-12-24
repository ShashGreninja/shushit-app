import { stage, along, ease, clamp, reduced } from "../stage.js";
import { page } from "../page.js";
import { demo } from "../demo.js";
import { NAMES } from "../data.js";
import { tide } from "../scenes/tide.js";
import { aperture } from "../scenes/aperture.js";
import { city } from "../scenes/city.js";
import { resonance } from "../scenes/resonance.js";
const $ = (s) => document.querySelector(s);

const first = stage($("#sea"), { make: tide, layers: 2, at: along([[0, 0], [0.12, 0.08], [0.4, 0.42], [0.53, 0.5], [0.85, 0.87], [1, 0.95]]) });
stage($("#lens"), { make: aperture, at: along([[0, 0], [0.1, 0.03], [0.38, 0.36], [0.48, 0.4], [0.64, 0.58], [0.86, 0.825], [1, 0.85]]) });
stage($("#city"), { make: city, at: along([[0, 0], [0.4, 0.35], [0.56, 0.46], [0.88, 0.95], [1, 1]]) });
stage($("#voice"), { make: resonance, at: along([[0, 0], [0.18, 0.05], [0.44, 0.44], [0.57, 0.52], [0.88, 0.95], [1, 1]]), each: (x, s) => { s.hold.style.setProperty("--floor", ease(0.8, 0.95, x)); $(".top").classList.toggle("on-light", x > 0.8); } });
stage($("#end"), { make: tide, layers: 2, at: along([[0, 0.5], [0.72, 0.02], [1, 0]]) });
demo();

// The names behind the big number slide as you scroll
const rows = [...document.querySelectorAll("[data-row]")], field = $("#many");
rows.forEach((row, i) => { const from = i * 27; row.textContent = [...NAMES.slice(from), ...NAMES.slice(0, from)].slice(0, 27).join("   "); });
const slide = () => { const b = field.getBoundingClientRect(); if (b.top > innerHeight || b.bottom < 0) return; const x = (innerHeight - b.top) / (innerHeight + b.height); rows.forEach((row, i) => { row.style.transform = "translateX(" + ((i % 2 ? x - 1 : -x) * 46 - (i % 2 ? 20 : 4)) + "vw)"; }); };
addEventListener("scroll", slide, { passive: true }); slide();

// A year of days. Each lit one is the last time an app used something
const year = $("#year"), lit = new Map([[364, 1], [363, 2], [363 - 1, 1], [361, 2], [360, 1], [359, 2], [322, 1], [247, 1], [171, 2], [58, 1]]);
let shown = reduced() ? 1 : 0;
function days() {
  const w = year.clientWidth, h = year.clientHeight, d = Math.min(2, devicePixelRatio), tall = h > w, across = tall ? 14 : 53, cell = w / across, g = year.getContext("2d");
  year.width = w * d; year.height = h * d; g.scale(d, d);
  for (let i = 0; i < 365; i++) {
    const x = ((tall ? i % 14 : Math.floor(i / 7)) + 0.5) * cell, y = ((tall ? Math.floor(i / 14) : i % 7) + 0.5) * cell, on = lit.get(i), at = clamp(shown * 1.5 - (i / 365) * 0.5);
    g.beginPath(); g.arc(x, y, cell * (on ? 0.12 + 0.32 * at : 0.12 + 0.05 * at), 0, 7); g.fillStyle = on === 2 ? "#FF4A1C" : on ? "#171212" : "rgba(23,18,18," + 0.24 * at + ")"; g.fill();
  }
}
new IntersectionObserver((seen, watch) => { if (!seen[0].isIntersecting) return; watch.disconnect(); const from = performance.now(), step = (now) => { shown = reduced() ? 1 : ease(0, 1500, now - from); days(); if (shown < 1) requestAnimationFrame(step); }; requestAnimationFrame(step); }, { threshold: 0.3 }).observe(year);
addEventListener("resize", days); days();

// One phase of an eclipse for each story
document.querySelectorAll(".phase").forEach((c, i) => {
  const n = 420, g = c.getContext("2d"), r = 128, m = n / 2; c.width = c.height = n;
  const glow = g.createRadialGradient(m, m, r * 0.9, m, m, n / 2); glow.addColorStop(0, "rgba(150,226,226," + (0.2 + i * 0.17) + ")"); glow.addColorStop(0.35, "rgba(70,150,160,.16)"); glow.addColorStop(1, "rgba(20,60,70,0)");
  g.fillStyle = glow; g.fillRect(0, 0, n, n);
  g.fillStyle = "#FFF6DF"; g.beginPath(); g.arc(m, m, r, 0, 7); g.fill();
  const off = [118, 72, 30, 3][i]; g.fillStyle = "#02080A"; g.beginPath(); g.arc(m + off, m - off * 0.35, r * 0.985, 0, 7); g.fill();
});
page(first);
