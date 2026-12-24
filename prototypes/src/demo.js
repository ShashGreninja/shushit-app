// The sample scan: presets change what is flagged, and choosing an app shows why
import { APPS, odd } from "./data.js";
import { detail } from "./parts.js";
export function demo(root = document) {
  const box = root.querySelector("[data-ledger]"), panel = root.querySelector("[data-detail]"), verdict = root.querySelector("[data-verdict]"), radios = [...root.querySelectorAll("[name=preset]")];
  if (!box) return null;
  let chosen = 2, preset = "Balanced";
  const show = () => {
    let count = 0;
    box.querySelectorAll("[data-app]").forEach((row) => {
      const app = APPS[row.dataset.app], off = odd(app, preset);
      count += off.length > 0;
      row.classList.toggle("odd", off.length > 0);
      row.classList.toggle("chosen", +row.dataset.app === chosen);
      row.querySelector("button").setAttribute("aria-pressed", +row.dataset.app === chosen);
      row.querySelectorAll("[data-k]").forEach((cell) => cell.classList.toggle("hit", off.includes(cell.dataset.k)));
    });
    panel.innerHTML = detail(APPS[chosen], preset);
    if (verdict) verdict.textContent = count + " of " + APPS.length + " apps worth a look";
  };
  const choose = (i) => { if (i !== chosen) { chosen = i; show(); } };
  box.addEventListener("click", (e) => { const row = e.target.closest("[data-app]"); if (row) choose(+row.dataset.app); });
  radios.forEach((r) => r.addEventListener("change", () => { preset = r.value; show(); }));
  show();
  return { choose };
}
