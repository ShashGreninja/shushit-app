import { note, closeSite, DAYS } from "./log.js";
import { DEFAULTS, send, troubled } from "./link.js";
import { left, wipe } from "./leave.js";

// One change at a time, so two tabs can't overwrite each other's notes
let queue = Promise.resolve();
const change = (edit) => (queue = queue.then(async () => {
  const saved = await chrome.storage.local.get({ uses: [], refused: 0, refusals: [], cleared: [] });
  await chrome.storage.local.set(edit(saved));
}).catch(console.error));

const refuse = () => change(({ refused, refusals }) => ({ refused: refused + 1, refusals: [...refusals.filter((t) => t >= Date.now() - DAYS * 864e5), Date.now()].slice(-2000) }));

chrome.runtime.onConnect.addListener((port) => {
  if (port.name !== "refusing" || !port.sender.tab || port.sender.tab.incognito) return;
  let here = false;
  port.onMessage.addListener(() => { here = true; });
  port.onDisconnect.addListener(() => { if (!here) refuse(); });
});

chrome.runtime.onMessage.addListener((message, sender) => {
  // Nothing is remembered from private windows
  if (!sender.tab || sender.tab.incognito) return;
  if (message.type === "refused") refuse();
  if (message.type !== "use" || !message.site) return;
  const { site, what, state } = message, tabId = sender.tab.id;
  change(({ uses }) => ({ uses: note(uses, { site, what, state, now: Date.now() }) }));
  if (state === "used") return;
  chrome.action.setBadgeBackgroundColor({ color: "#FF6B3D" });
  chrome.action.setBadgeText({ tabId, text: state === "started" ? "ON" : "" }).catch(() => {});
  if (state === "started") chrome.storage.session.set({ ["tab" + tabId]: site });
});

// A tab that crashes or closes suddenly can't say that it stopped
chrome.tabs.onRemoved.addListener(async (tabId) => {
  const key = "tab" + tabId, site = (await chrome.storage.session.get(key))[key];
  if (!site) return;
  await chrome.storage.session.remove(key);
  change(({ uses }) => ({ uses: closeSite(uses, site, Date.now()) }));
});
chrome.runtime.onStartup.addListener(() => change(({ uses }) => ({ uses: uses.map((u) => (u.ended ? u : { ...u, ended: u.started })) })));

// The app hears about every change, one message at a time
let sending = false, again = false;
async function share() {
  if (sending) { again = true; return; }
  sending = true;
  do {
    again = false;
    const saved = await chrome.storage.local.get(DEFAULTS);
    if (!saved.linked) continue;
    // Without the permission there is no function to call
    const problem = chrome.runtime.sendNativeMessage ? await send(saved) : { why: "stopped", detail: "The browser took away the permission to reach the app." };
    if (problem) console.warn("Shushit couldn't reach its app:", problem.detail);
    if (problem || saved.trouble) await chrome.storage.local.set({ trouble: troubled(saved.trouble, Date.now(), problem) });
  } while (again);
  sending = false;
}
chrome.storage.onChanged.addListener((changes, area) => { if (area === "local" && (changes.uses || changes.refusals || changes.cleared)) share(); });

// What was open is kept on disk, so a site still gets cleared when the whole browser was closed
let looking = Promise.resolve();
const look = () => (looking = looking.then(async () => {
  const { forget, open: was } = await chrome.storage.local.get({ forget: [], open: {} });
  if (!forget.length || !chrome.browsingData) return;
  const { open, gone } = left(forget, was, (await chrome.tabs.query({})).flatMap((t) => [t.url, t.pendingUrl]).filter(Boolean));
  const names = Object.keys(gone);
  for (const site of names) await wipe(site, gone[site]);
  if (JSON.stringify(open) !== JSON.stringify(was)) await chrome.storage.local.set({ open });
  if (names.length) await change(({ cleared }) => ({ cleared: [...cleared.filter((t) => t >= Date.now() - DAYS * 864e5), ...names.map(() => Date.now())].slice(-2000) }));
}).catch(console.error));
chrome.tabs.onRemoved.addListener(look);
chrome.tabs.onUpdated.addListener((id, changed) => { if (changed.url || changed.status === "complete") look(); });
chrome.runtime.onStartup.addListener(() => setTimeout(look, 5000));
chrome.storage.onChanged.addListener((changes, area) => { if (area === "local" && changes.forget) look(); });
