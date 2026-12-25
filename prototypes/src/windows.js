// The opening: lit windows leave their building and settle as marks around the lens, while the dark lifts off it
import { reduced, clamp } from "./stage.js";
const glide = (t) => (t < 0.5 ? 4 * t * t * t : 1 - (2 - 2 * t) ** 3 / 2);
const mix = (a, b, t) => a + (b - a) * t;
const wait = (ms) => new Promise((done) => setTimeout(done, ms));

export function windows(first) {
  const el = document.querySelector(".opening"), root = document.documentElement;
  const panes = [...el.querySelectorAll("i")], veil = el.querySelector(".veil");
  const finish = () => { root.classList.remove("loading"); el.remove(); };

  Promise.race([Promise.all([first.ready, wait(reduced() ? 0 : 1800)]), wait(4500)]).then(() => {
    if (reduced() || !first.scene) {
      root.classList.add("lit");
      el.animate([{ opacity: 1 }, { opacity: 0 }], { duration: 600, fill: "forwards" }).onfinish = finish;
      return;
    }
    const starts = panes.map((pane) => { const b = pane.getBoundingClientRect(); return { pane, x: b.x + b.width / 2, y: b.y + b.height / 2, w: b.width, h: b.height }; });
    // Where the ends of a mark on the front ring are on the page right now. The lens keeps drifting, so this is asked every frame
    const mark = (a) => [1.262, 1.338].map((r) => first.scene.at(0, r * Math.cos(a), r * Math.sin(a), 0.74));
    const about = (x, y, list) => { const cx = list.reduce((s, p) => s + x(p), 0) / list.length, cy = list.reduce((s, p) => s + y(p), 0) / list.length; return [...list].sort((p, q) => Math.atan2(y(p) - cy, x(p) - cx) - Math.atan2(y(q) - cy, x(q) - cx)); };
    // Pairing both by their angle keeps the windows from crossing each other
    const from = about((p) => p.x, (p) => p.y, starts);
    const to = about((p) => p.at[0], (p) => p.at[1], panes.map((_, i) => { const a = i * Math.PI / 12; return { a, at: mark(a)[0] }; }));
    panes.forEach((pane) => { pane.style.animation = "none"; pane.style.background = "#FFB66C"; });

    const begun = performance.now();
    const step = (now) => {
      const t = (now - begun) / 1000;
      veil.style.opacity = 1 - glide(clamp((t - 0.35) / 1.75));
      from.forEach((f, i) => {
        const e = glide(clamp((t - i * 0.016) / 1.7)), [[ax, ay], [bx, by]] = mark(to[i].a + (1 - e) * 0.9);
        let turn = Math.atan2(by - ay, bx - ax) + Math.PI / 2; turn = Math.atan(Math.tan(turn));
        const x = mix(f.x, (ax + bx) / 2, e) - f.x, y = mix(f.y, (ay + by) / 2, e) - f.y;
        f.pane.style.transform = `translate(${x}px,${y}px) rotate(${turn * e}rad) scale(${mix(1, 3 / f.w, e)},${mix(1, Math.hypot(bx - ax, by - ay) / f.h, e)})`;
        f.pane.style.background = `color-mix(in srgb, #FFB66C, #DCE6E3 ${clamp((e - 0.45) / 0.55) * 100}%)`;
        f.pane.style.opacity = 1 - clamp((t - 2.05) / 0.7);
      });
      if (t > 1.25) root.classList.add("lit");
      if (t < 2.8) requestAnimationFrame(step); else finish();
    };
    requestAnimationFrame(step);
  });
}
