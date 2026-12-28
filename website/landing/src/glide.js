// Links within the page travel there. A near place is scrolled to, a far one is reached through a short fade
import { reduced } from "./stage.js";
export function glide() {
  const main = document.querySelector("main");
  let going = 0;
  for (const kind of ["wheel", "touchstart", "keydown"]) addEventListener(kind, () => { going++; }, { passive: true });
  document.addEventListener("click", (e) => {
    const link = e.target.closest('a[href^="#"]');
    if (!link || link.classList.contains("skip") || reduced()) return;
    const place = link.hash.length > 1 ? document.querySelector(link.hash) : null;
    if (link.hash.length > 1 && !place) return;
    e.preventDefault();
    const top = () => (place ? place.getBoundingClientRect().top + scrollY : 0), from = scrollY, far = Math.abs(top() - from), mine = ++going;
    const arrive = () => { history.pushState(null, "", link.hash || location.pathname); if (place) { place.tabIndex = -1; place.focus({ preventScroll: true }); } };
    if (far > innerHeight * 9) {
      main.animate([{ opacity: 1 }, { opacity: 0 }], { duration: 320, easing: "ease-in", fill: "forwards" }).onfinish = (done) => {
        scrollTo({ top: top(), behavior: "instant" }); arrive();
        setTimeout(() => { main.animate([{ opacity: 0 }, { opacity: 1 }], { duration: 620, easing: "ease-out" }); done.target.cancel(); }, 90);
      };
      return;
    }
    const long = Math.min(3000, 600 + far * 0.38), begun = performance.now();
    const step = (now) => {
      if (mine !== going) return;
      const t = Math.min(1, (now - begun) / long), k = t < 0.5 ? 4 * t * t * t : 1 - (2 - 2 * t) ** 3 / 2;
      scrollTo({ top: from + (top() - from) * k, behavior: "instant" });
      if (t < 1) requestAnimationFrame(step); else arrive();
    };
    requestAnimationFrame(step);
  });
}
