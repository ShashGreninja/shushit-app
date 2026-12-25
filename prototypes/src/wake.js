// The opening: marks light up around the shut eye of the logo. Then it opens until the page is all it sees, and the marks settle on the lens
import { reduced, clamp } from "./stage.js";
import { eye, draw, SHUT, MARKS } from "./eye.js";
const RING = 104;
const glide = (t) => (t < 0.5 ? 4 * t * t * t : 1 - (2 - 2 * t) ** 3 / 2);
const mix = (a, b, t) => a + (b - a) * t, TAU = Math.PI * 2;
const wait = (ms) => new Promise((done) => setTimeout(done, ms));

export function wake(first) {
  const el = document.querySelector(".opening"), root = document.documentElement, svg = el.querySelector("svg"), marks = [...el.querySelectorAll("i")];
  const finish = () => { root.classList.remove("loading"); el.remove(); };
  const fade = () => { root.classList.add("lit"); el.animate([{ opacity: 1 }, { opacity: 0 }], { duration: 600, fill: "forwards" }).onfinish = finish; };
  // Someone who reloads further down the page, or scrolls away meanwhile, isn't looking at the lens
  const gone = () => !first.scene || scrollY > innerHeight * 2;
  Promise.race([Promise.all([first.ready, wait(reduced() ? 0 : 1750)]), wait(700).then(() => (scrollY > innerHeight * 2 ? null : wait(3800)))]).then(() => {
    if (reduced() || gone()) { fade(); return; }
    const cx = innerWidth / 2, cy = innerHeight / 2, far = Math.max(innerWidth, innerHeight);
    // The ends of a mark on the front ring of the lens, from the middle of the page. The lens keeps drifting, so this is asked every frame
    const seat = (a) => [1.262, 1.338].map((r) => { const [x, y] = first.scene.at(0, r * Math.sin(a), r * Math.cos(a), 0.74); return [x - cx, y - cy]; });
    marks.forEach((m) => { m.style.animation = "none"; });
    const begun = performance.now();
    const step = (now) => {
      if (gone()) { fade(); return; }
      const t = (now - begun) / 1000, [mx, my] = first.scene.at(0, 0, 0, 0.7);
      // It opens a little and looks, then all the way
      const peek = glide(clamp(t / 0.75)) * 0.5 + glide(clamp((t - 0.6) / 0.9)) * 0.5, grow = clamp((t - 0.55) / 1.75) ** 3, go = glide(clamp((t - 0.37) / 1.75));
      draw(svg, eye({ x: (mx - cx) * go, y: (my - cy) * go, half: mix(SHUT.half, far * 1.7, grow), up: mix(SHUT.up, far * 1.25, grow), down: mix(SHUT.down, far * 1.25, grow), open: peek, lid: SHUT.lid * (1 - 0.6 * peek), lash: SHUT.lash * (1 - clamp(t / 0.5)) }));
      svg.querySelector(".lash").style.opacity = 1 - clamp((t - 0.2) / 0.3);
      marks.forEach((m, i) => {
        const a = i / MARKS * TAU, k = glide(clamp((t - 0.3 - Math.abs(i - MARKS / 2) * 0.006) / 1.75)), [[ax, ay], [bx, by]] = seat(a - (1 - k) * 0.7);
        // Turning is taken the short way round
        let to = Math.atan2(by - ay, bx - ax) + Math.PI / 2; to = a + Math.atan2(Math.sin(to - a), Math.cos(to - a));
        const x = mix(Math.sin(a) * RING, (ax + bx) / 2, k), y = mix(-Math.cos(a) * RING, (ay + by) / 2, k);
        m.style.transform = `translate(${x}px,${y}px) rotate(${mix(a, to, k)}rad) scale(1,${mix(1, Math.hypot(bx - ax, by - ay) / 12, k)})`;
        m.style.opacity = 1 - clamp((t - 2.2) / 1);
      });
      if (t > 1.5) root.classList.add("lit");
      if (t < 3.3) requestAnimationFrame(step); else finish();
    };
    requestAnimationFrame(step);
  });
}
