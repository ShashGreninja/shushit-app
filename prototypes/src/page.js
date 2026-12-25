// What all three pages do besides their scenes
import { start, rises, opening } from "./stage.js";
export function page(first, { open = opening, light: also = () => false } = {}) {
  const top = document.querySelector(".top");
  let y = scrollY;
  addEventListener("scroll", () => { const now = scrollY; if (Math.abs(now - y) > 6) { top.classList.toggle("away", now > y && now > innerHeight * 0.6); y = now; } }, { passive: true });
  top.addEventListener("focusin", () => top.classList.remove("away"));
  // The logo and links turn dark over light sections
  const light = [...document.querySelectorAll("[data-light]")];
  if (light.length) addEventListener("scroll", () => top.classList.toggle("on-light", also() || light.some((el) => { const b = el.getBoundingClientRect(); return b.top < 44 && b.bottom > 44; })), { passive: true });
  start(); rises(); open(first);
}
