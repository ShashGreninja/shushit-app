// Clears what a site stored in the browser once its last tab is gone, for the sites people choose.

/** The part of an address that shares cookies. Browsers use a long list for this; the short country endings cover the common cases. */
export function family(host) {
  if (/^[\d.]+$|^\[/.test(host)) return host;
  const parts = host.split("."), short = parts.length > 2 && parts.at(-1).length === 2 && /^(co|com|org|net|gov|gob|edu|ac|or|ne|go)$/.test(parts.at(-2));
  return parts.slice(short ? -3 : -2).join(".");
}

const hostOf = (url) => { try { return /^https?:$/.test(new URL(url).protocol) ? new URL(url).hostname : null; } catch { return null; } };

/** Which chosen sites are open now, and which were open before and have just been left. */
export function left(chosen, wasOpen, urls) {
  const families = new Set(urls.map(hostOf).filter(Boolean).map(family));
  const open = chosen.filter((site) => families.has(family(site)));
  return { open, gone: chosen.filter((site) => wasOpen.includes(site) && !open.includes(site)) };
}

export async function wipe(site, remove = (...what) => chrome.browsingData.remove(...what)) {
  const hosts = [...new Set([site, family(site), "www." + family(site)])];
  await remove({ origins: hosts.flatMap((h) => ["https://" + h, "http://" + h]) }, { cookies: true, localStorage: true, indexedDB: true, cacheStorage: true, serviceWorkers: true });
}
