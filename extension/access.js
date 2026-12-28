// What sites may ask for. The choices are kept as plain data, and the browser's own site settings do the blocking.
export const THINGS = ["camera", "microphone", "location", "notifications"];
export const NOTHING = { everywhere: {}, sites: {} };

/** A copy of the choices with one changed. "site" is null for every site, and no "setting" forgets the choice. */
export function choose(choices, site, what, setting) {
  const next = structuredClone(choices), place = site ? (next.sites[site] ??= {}) : next.everywhere;
  if (setting) place[what] = setting; else delete place[what];
  if (site && !Object.keys(place).length) delete next.sites[site];
  return next;
}

/** What the button for one thing on one site does next: the choice to save, or null to forget it. */
export function next(choices, site, what, now) {
  const everywhere = choices.everywhere[what], own = choices.sites[site]?.[what];
  if (now !== "block") return everywhere === "block" && own ? null : "block";
  // Forgetting is enough when this site's own choice is all that blocks it
  return own === "block" && everywhere !== "block" ? null : "ask";
}

/** The rules to hand to the browser for one thing. The one for a single site wins over the one for all. */
export function rules(choices, what) {
  const list = [];
  if (choices.everywhere[what]) list.push({ primaryPattern: "<all_urls>", setting: choices.everywhere[what] });
  for (const [site, own] of Object.entries(choices.sites)) {
    if (own[what]) for (const scheme of ["http", "https"]) list.push({ primaryPattern: `${scheme}://${site}:*/*`, setting: own[what] });
  }
  return list;
}

/** Replaces every rule this extension made. The browser's own settings for a site are never touched, and return once ours are gone. */
export async function apply(choices, settings = chrome.contentSettings) {
  for (const what of THINGS) {
    await settings[what].clear({});
    for (const rule of rules(choices, what)) await settings[what].set(rule);
  }
}
