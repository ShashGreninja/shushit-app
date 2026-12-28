// Clears what a site stored in the browser once its last tab is gone, for the sites people choose.

// Places where every name in front belongs to somebody else
const SHARED = /(^|\.)(github\.io|gitlab\.io|pages\.dev|workers\.dev|netlify\.app|vercel\.app|web\.app|firebaseapp\.com|herokuapp\.com|onrender\.com|fly\.dev|azurewebsites\.net|cloudfront\.net|amazonaws\.com|appspot\.com|run\.app|blogspot\.com|wordpress\.com|tumblr\.com|weebly\.com|wixsite\.com|myshopify\.com|notion\.site|glitch\.me|replit\.app|surge\.sh|neocities\.org|itch\.io|substack\.com|ngrok\.io|ngrok-free\.app)$/;

/** The part of an address that shares cookies. Browsers use a long list for this; the short country endings cover the common cases. */
export function family(host) {
  if (/^[\d.]+$|^\[/.test(host) || SHARED.test(host)) return host;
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