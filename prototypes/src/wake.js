// The opening: marks light up around the shut eye of the logo. The eye opens on the lens, which has been behind it all along,
// and the ring of marks turns out to be the ring on the lens. Both move into place together
import { reduced, clamp } from "./stage.js";
import { eye, draw, SHUT, MARKS } from "./eye.js";
const RING = 104, TAU = Math.PI * 2;
const glide = (t) => (t < 0.5 ? 4 * t * t * t : 1 - (2 - 2 * t) ** 3 / 2);
const mix = (a, b, t) => a + (b - a) * t;
const wait = (ms) => new Promise((done) => setTimeout(done, ms));
/** How far the lens has come: 1 when it's in its place */
export const coming = { at: 1 };

export function wake(first) {
  const el = document.querySelector(".opening"), root = document.documentElement, svg = el.querySelector("svg"), marks = [...el.querySelectorAll("i")];
  const [dark, lid, lash] = svg.children;
  const place = (k) => { coming.at = k; if (first.scene) first.scene.arrive(k, RING); };
  const finish = () => { place(1); root.classList.remove("loading"); el.remove(); };
  const fade = () => { place(1); root.classList.add("lit"); el.animate([{ opacity: 1 }, { opacity: 0 }], { duration: 600, fill: "forwards" }).onfinish = finish; };
  // Someone who reloads further down the page, or scrolls away meanwhile, isn't looking at the lens
  const gone = () => !first.scene || scrollY > innerHeight * 2;
  Promise.race([Promise.all([first.ready, wait(reduced() ? 0 : 1750)]), wait(700).then(() => (scrollY > innerHeight * 2 ? null : wait(3800)))]).then(() => {
    if (reduced() || gone()) { fade(); return; }
    // The ends of a mark on the front ring of the lens, from the middle of the page
    const seat = (a) => [1.262, 1.338].map((r) => { const [x, y] = first.scene.at(0, r * Math.sin(a), r * Math.cos(a), 0.74); return [x - innerWidth / 2, y - innerHeight / 2]; });
    marks.forEach((m) => { m.style.animation = "none"; });
    place(0);
    let begun = 0;
    const step = (now) => {
      if (gone()) { fade(); return; }
      // The lens is drawn in the middle before anything shows it
      if (!begun) { begun = now + 60; requestAnimationFrame(step); return; }
      const t = Math.max(0, (now - begun) / 1000), wide = glide(clamp(t / 1.05)), [mx, my] = first.scene.at(0, 0, 0, 0.74);
      draw(svg, eye({ x: mx - innerWidth / 2, y: my - innerHeight / 2, half: mix(SHUT.half, 94, wide), up: mix(SHUT.up, 92, wide), down: mix(SHUT.down, 92, wide), open: wide, lid: SHUT.lid * (1 - 0.8 * wide), lash: SHUT.lash * (1 - clamp(t / 0.4)) }));
      lash.style.opacity = 1 - clamp(t / 0.35); lid.style.opacity = 1 - clamp((t - 0.6) / 0.45); dark.style.opacity = 1 - glide(clamp((t - 0.55) / 0.9));
      const settle = glide(clamp(t / 0.7));
      marks.forEach((m, i) => {
        const a = i / MARKS * TAU, [[ax, ay], [bx, by]] = seat(a);
        // Turning is taken the short way round
        let to = Math.atan2(by - ay, bx - ax) + Math.PI / 2; to = a + Math.atan2(Math.sin(to - a), Math.cos(to - a));
        const x = mix(Math.sin(a) * RING, (ax + bx) / 2, settle), y = mix(-Math.cos(a) * RING, (ay + by) / 2, settle);
        m.style.transform = `translate(${x}px,${y}px) rotate(${mix(a, to, settle)}rad) scale(1,${mix(1, Math.hypot(bx - ax, by - ay) / 12, settle)})`;
        m.style.opacity = 1 - clamp((t - 1.9) / 0.9);
      });
      place(glide(clamp((t - 0.6) / 1.9)));
      if (t > 1.9) root.classList.add("lit");
      if (t < 2.85) requestAnimationFrame(step); else finish();
    };
    requestAnimationFrame(step);
  });
}
