// What the extension remembers: plain functions, so they can be tested without a browser.
export const DAYS = 30;

/** Adds a use, or ends the open one. Returns a new list without anything older than 30 days. */
export function note(uses, { site, what, state, now }) {
  const kept = uses.filter((u) => u.started >= now - DAYS * 864e5);
  if (state === "stopped") {
    const open = kept.findLast((u) => u.site === site && u.what === what && !u.ended);
    return open ? kept.map((u) => (u === open ? { ...u, ended: now } : u)) : kept;
  }
  return [...kept, state === "used" ? { site, what, started: now, ended: now } : { site, what, started: now }].slice(-2000);
}
/** Ends whatever a site still had open, for when its last tab has closed. */
export function closeSite(uses, site, now) { return uses.map((u) => (u.site === site && !u.ended ? { ...u, ended: now } : u)); }
/** The newest use of each thing by each site, newest first. */
export function latest(uses) {
  const seen = new Map();
  for (const u of uses) { const key = u.site + " " + u.what, old = seen.get(key); if (!old || u.started >= old.started) seen.set(key, u); }
  return [...seen.values()].sort((a, b) => b.started - a.started);
}
export function when(use, now) {
  if (!use.ended) return "Using it now";
  const minutes = Math.floor((now - use.started) / 6e4), hours = Math.floor(minutes / 60), days = Math.floor(hours / 24);
  const say = (n, word) => `${n} ${word}${n === 1 ? "" : "s"} ago`;
  return minutes < 1 ? "Just now" : minutes < 60 ? say(minutes, "minute") : hours < 24 ? say(hours, "hour") : say(days, "day");
}
