// The logo's eye at any size: two lids that meet at the corners. Shut, both hang in the lower curve with three lashes, which is the logo
const STEPS = 48, XS = Array.from({ length: STEPS + 1 }, (_, i) => -Math.cos(Math.PI * i / STEPS));
const n = (v) => v.toFixed(1);

/** `open` goes from 0 to 1. `lid` is how thick each lid is in the middle; they thin out at the corners. */
export function eye({ x = 0, y = 0, half, up, down, open, lid, lash = 0 }) {
  const top = down + (-up - down) * open, reach = (t) => Math.pow(1 - t * t, 0.88);
  let upper = "", upperBack = "", lower = "", lowerBack = "", back = "";
  XS.forEach((t, i) => {
    const px = n(x + t * half), a = y + top * reach(t), b = y + down * reach(t), k = lid * (0.06 + 0.94 * (1 - t * t)), go = (i ? "L" : "M") + px + " ";
    upper += go + n(a); upperBack = "L" + px + " " + n(a - k) + upperBack;
    lower += go + n(b); lowerBack = "L" + px + " " + n(b + k) + lowerBack;
    back = "L" + px + " " + n(b) + back;
  });
  const lashes = [-0.56, 0, 0.56].map((t) => {
    const px = x + t * half, py = y + down * reach(t) + lid * 0.5, lean = t * 0.9, long = Math.hypot(lean, 1);
    return "M" + n(px) + " " + n(py) + "L" + n(px + lean / long * lash) + " " + n(py + lash / long);
  }).join("");
  return {
    /** Everything except what can be seen between the lids */
    dark: "M-9999 -9999H9999V9999H-9999Z" + upper + back + "Z",
    lids: upper + upperBack + "Z" + lower + lowerBack + "Z", lashes, width: lid * 1.7 * Math.min(1, lash / (lid * 1.5)),
  };
}
/** The eye in the loader, and how many marks are around it */
export const SHUT = { half: 46, up: 24, down: 24, open: 0, lid: 4.6, lash: 13 }, MARKS = 48;
export const shapes = (e) => `<path class="dark" fill-rule="evenodd" d="${e.dark}"/><path class="lid" d="${e.lids}"/><path class="lash" stroke-width="${e.width}" d="${e.lashes}"/>`;
export function draw(svg, e) {
  const [dark, lid, lash] = svg.children;
  dark.setAttribute("d", e.dark); lid.setAttribute("d", e.lids); lash.setAttribute("d", e.lashes); lash.setAttribute("stroke-width", e.width);
}
