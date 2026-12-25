// Ties scenes to scrolling. A tall <section class="stage"> holds a sticky <div class="hold">, and its scene moves with how far you are through it.
const calm = matchMedia("(prefers-reduced-motion: reduce)");
export const reduced = () => calm.matches;
export const clamp = (x, a = 0, b = 1) => Math.min(b, Math.max(a, x));
export const ease = (a, b, x) => { const v = clamp((x - a) / (b - a)); return v * v * (3 - 2 * v); };
/** Follows a list of [scroll, scene] points, so a scene can wait while there is something to read. */
export const along = (points) => (x) => {
  for (let i = 1; i < points.length; i++) if (x <= points[i][0]) { const [a, u] = points[i - 1], [b, v] = points[i]; return u + (v - u) * clamp((x - a) / (b - a || 1)); }
  return points[points.length - 1][1];
};

export const pointer = { x: 0, y: 0, tx: 0, ty: 0, used: false };
const stages = [];
let quality = 1, slow = [], last = 0, moved = 0, readied = 0;

/** An `early` scene is made ready behind the loader, so that it doesn't hold up the first screen. */
export function stage(section, { make, layers = 1, at = (x) => x, each, early = false } = {}) {
  const hold = section.querySelector(".hold");
  const cues = [...section.querySelectorAll("[data-cue]")].map((el) => ({ el, when: el.dataset.cue.split(" ").map(Number) }));
  const s = { section, hold, cues, make, layers, at, each, early, x: -1, rode: -1, time: 0, scene: null, first: null };
  s.ready = new Promise((done) => { s.first = done; });
  stages.push(s);
  return s;
}

function mount(s) {
  const canvases = Array.from({ length: s.layers }, () => { const c = document.createElement("canvas"); c.setAttribute("aria-hidden", "true"); return c; });
  (s.hold.querySelector(".scene") || s.hold).prepend(...canvases);
  try { s.scene = s.make(...canvases); s.canvases = canvases; fit(s); } catch (error) {
    // Without WebGL 2 the still picture behind the scene stays
    canvases.forEach((c) => c.remove()); s.make = null; s.first();
  }
}
function unmount(s) { s.scene.dispose(); s.canvases.forEach((c) => c.remove()); s.scene = null; s.hold.classList.remove("live"); }
function fit(s) { if (s.scene) s.scene.size(s.hold.clientWidth, s.hold.clientHeight, quality); s.x = -1; }

function frame(now) {
  requestAnimationFrame(frame);
  if (document.hidden) { last = now; return; }
  const dt = Math.min(0.1, (now - last) / 1000), vh = innerHeight, still = reduced();
  let drawn = false;
  pointer.x += (pointer.tx - pointer.x) * (1 - Math.exp(-dt * 4)); pointer.y += (pointer.ty - pointer.y) * (1 - Math.exp(-dt * 4));
  // Getting a scene ready takes a moment, so it's done early, while the page is still. One at a time
  const rest = now - moved > 260 && now - readied > 400 && !document.documentElement.classList.contains("loading");
  const behind = document.documentElement.classList.contains("loading") && !document.documentElement.classList.contains("waking") && now - readied > 120 && stages[0].hold.classList.contains("live");
  let one = false;
  for (const s of stages) {
    const box = s.section.getBoundingClientRect(), seen = box.top < vh && box.bottom > 0;
    const near = box.top < vh * 1.2 && box.bottom > -vh * 0.4, soon = (rest || (s.early && behind)) && !one && box.top < vh * 9 && box.bottom > -vh * 4;
    if (s.make && !s.scene && (near || soon)) { mount(s); one = true; readied = now; if (s.scene && !seen) s.scene.draw(s.at(box.top > 0 ? 0 : 1), 0, 0, 0, s.section.dataset.alone !== undefined); }
    else if (s.scene && (box.top > vh * 14 || box.bottom < -vh * 8)) unmount(s);
    if (!seen) { s.x = -1; continue; }
    const goal = clamp(-box.top / Math.max(1, box.height - vh)), jump = s.x < 0 || still;
    const x = jump ? goal : Math.abs(goal - s.x) < 0.0001 ? goal : s.x + (goal - s.x) * (1 - Math.exp(-dt * 9));
    // How many screens it has moved since its top edge came into view: 1 when it starts to hold still
    const come = (vh - box.top) / vh, rode = jump ? come : s.rode + (come - s.rode) * (1 - Math.exp(-dt * 9));
    if (still && x === s.x && rode === s.rode) continue;
    s.x = x; s.rode = rode;
    if (!still) s.time += dt;
    if (s.scene) { s.scene.draw(s.at(x), s.time, pointer.x, pointer.y, s.section.dataset.alone !== undefined); drawn = true; if (!s.hold.classList.contains("live")) { s.hold.classList.add("live"); s.first(); } }
    for (const { el, when: [a, b, c = 2, d = 3] } of s.cues) {
      const on = ease(a, b, x), off = ease(c, d, x), o = a < 0 ? 1 - off : on - off;
      el.style.opacity = o; el.style.visibility = o > 0.01 ? "visible" : "hidden";
      el.style.setProperty("--shift", still ? 0 : (a < 0 ? 0 : 1 - on) - off);
    }
    if (s.each) s.each(x, s);
  }
  // A slow graphics card gets fewer pixels, not fewer frames
  if (drawn && last && now - last < 500) {
    slow.push(now - last);
    if (slow.length === 40) { if (slow.filter((t) => t > 30).length > 26 && quality > 0.5) { quality *= 0.75; stages.forEach(fit); } slow = []; }
  }
  last = now;
}

export function start() {
  addEventListener("scroll", () => { moved = performance.now(); }, { passive: true });
  addEventListener("resize", () => stages.forEach(fit));
  addEventListener("pointermove", (e) => { if (e.pointerType === "mouse") { pointer.tx = (e.clientX / innerWidth - 0.5) * 2; pointer.used = true; pointer.ty = (e.clientY / innerHeight - 0.5) * 2; } }, { passive: true });
  requestAnimationFrame(frame);
}

/** Things that rise into place once, when first seen. */
export function rises() {
  if (reduced() || !("IntersectionObserver" in window)) return;
  const watch = new IntersectionObserver((seen) => seen.forEach((e) => { if (e.isIntersecting) { e.target.classList.add("in"); watch.unobserve(e.target); } }), { rootMargin: "0px 0px -12% 0px" });
  document.querySelectorAll(".rise").forEach((el) => { el.classList.add("wait"); watch.observe(el); });
}

/** The opening: goes away when the first scene has been drawn, and never later than four seconds. */
export function opening(first) {
  const el = document.querySelector(".opening");
  if (!el) return;
  const least = new Promise((done) => setTimeout(done, reduced() ? 0 : 1500)), most = new Promise((done) => setTimeout(done, 4000));
  Promise.race([Promise.all([first.ready, least]), most]).then(() => {
    document.documentElement.classList.remove("loading");
    setTimeout(() => el.remove(), 1400);
  });
}
