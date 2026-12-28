// Questions roll open and closed. Opening one closes the last. Without this script they still open, just at once
import { reduced } from "./stage.js";
export function asks(root) {
  const items = [...root.querySelectorAll("details")].map((box) => {
    const roll = document.createElement("div"); roll.className = "roll";
    roll.append(...[...box.children].filter((c) => c.tagName !== "SUMMARY")); box.append(roll);
    box.removeAttribute("name"); box.classList.toggle("opened", box.open);
    return { box, roll, run: null };
  });
  const set = (item, open) => {
    const { box, roll } = item;
    if (box.classList.contains("opened") === open) return;
    const height = box.open ? roll.offsetHeight : 0, seen = box.open ? getComputedStyle(roll).opacity : 0;
    if (item.run) item.run.cancel();
    box.classList.toggle("opened", open);
    if (open) box.open = true;
    const goal = open ? roll.scrollHeight : 0;
    item.run = roll.animate([{ height: height + "px", opacity: seen }, { height: goal + "px", opacity: open ? 1 : 0 }], { duration: reduced() ? 0 : 560, easing: "cubic-bezier(.32,.72,.12,1)", fill: "both" });
    item.run.onfinish = () => { if (!open) box.open = false; item.run.cancel(); item.run = null; };
  };
  items.forEach((item) => item.box.querySelector("summary").addEventListener("click", (e) => {
    e.preventDefault();
    const open = !item.box.classList.contains("opened");
    items.forEach((other) => set(other, other === item && open));
  }));
}
