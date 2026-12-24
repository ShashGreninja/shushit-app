import { note, closeSite } from "./log.js";

// One change at a time, so two tabs can't overwrite each other's notes
let queue = Promise.resolve();
const change = (edit) => (queue = queue.then(async () => {
  const saved = await chrome.storage.local.get({ uses: [], refused: 0 });
  await chrome.storage.local.set(edit(saved));
}).catch(console.error));

chrome.runtime.onMessage.addListener((message, sender) => {
  // Nothing is remembered from private windows
  if (!sender.tab || sender.tab.incognito) return;
  if (message.type === "refused") change(({ refused }) => ({ refused: refused + 1 }));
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
