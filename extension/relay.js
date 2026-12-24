// Carries notes from the page to the extension. A page can fake them, so only known words get through.
const parents = location.ancestorOrigins;
const topSite = parents && parents.length ? new URL(parents[parents.length - 1]).hostname : location.hostname;
const inUse = new Set();
const send = (what, state) => {
  try { chrome.runtime.sendMessage({ type: "use", site: topSite, what, state }).catch(() => {}); } catch { /* the extension was just updated */ }
};
document.addEventListener("shushit-use", (event) => {
  const [what, state] = String(event.detail).split(" ");
  if (!["microphone", "camera", "location", "screen"].includes(what) || !["started", "stopped", "used"].includes(state)) return;
  if (state === "started") inUse.add(what); else inUse.delete(what);
  send(what, state);
});
// Leaving the page ends whatever it was using
addEventListener("pagehide", () => { inUse.forEach((what) => send(what, "stopped")); inUse.clear(); });
