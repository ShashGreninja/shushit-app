// Clears what a site stored in the browser once its last tab is gone, for the sites people choose.

/** The part of an address that shares cookies. Browsers use a long list for this; the short country endings cover the common cases. */
export function family(host) {
  if (/^[\d.]+$|^\[/.test(host)) return host;
  const parts = host.split("."), short = parts.length > 2 && parts.at(-1).length === 2 && /^(co|com|org|net|gov|gob|edu|ac|or|ne|go)$/.test(parts.at(-2));
  return parts.slice(short ? -3 : -2).join(".");
}

const webAddress = (url) => { try { const u = new URL(url); return /^https?:$/.test(u.protocol) ? u : null; } catch { return null; } };

/**
 * Which chosen sites are open now, each with every address of theirs seen since they were opened, and which have just been left.
 * The exact addresses matter, because a page's stored data belongs to one of them.
 */
export function left(chosen, was, urls) {
  const now = urls.map(webAddress).filter(Boolean), open = {}, gone = {};
  for (const site of chosen) {
    const here = now.filter((u) => family(u.hostname) === family(site)).map((u) => u.origin);
    if (here.length) open[site] = [...new Set([...(was[site] || []), ...here])].sort(); else if (was[site]) gone[site] = was[site];
  }
  return { open, gone };
}

export async function wipe(site, seen, remove = (...what) => chrome.browsingData.remove(...what)) {
  const origins = [site, family(site), "www." + family(site)].flatMap((h) => ["https://" + h, "http://" + h]);
  await remove({ origins: [...new Set([...seen, ...origins])] }, { cookies: true, localStorage: true, indexedDB: true, cacheStorage: true, serviceWorkers: true });
}