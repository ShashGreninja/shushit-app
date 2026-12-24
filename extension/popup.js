import { latest, when } from "./log.js";

const $ = (id) => document.getElementById(id);
const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
const site = tab && /^https?:/.test(tab.url || "") ? new URL(tab.url).hostname : null;

async function show() {
  const { uses, refused, paused } = await chrome.storage.local.get({ uses: [], refused: 0, paused: [] });
  $("refused").textContent = refused ? `Optional cookies refused ${refused} time${refused === 1 ? "" : "s"}` : "No cookie banners refused yet";
  const all = latest(uses), here = all.filter((u) => u.site === site), others = all.filter((u) => u.site !== site).slice(0, 6);
  const fill = (list, items, words) => list.replaceChildren(...items.map((u) => {
    const row = document.createElement("li"), a = document.createElement("span"), b = document.createElement("span");
    a.textContent = words(u); b.textContent = when(u, Date.now()); row.append(a, b); row.classList.toggle("now", !u.ended);
    return row;
  }));
  fill($("here"), here, (u) => u.what[0].toUpperCase() + u.what.slice(1));
  fill($("others"), others, (u) => `${u.site}, ${u.what}`);
  $("here-title").hidden = !site;
  $("here-title").textContent = here.length ? site : `${site} hasn't used your camera, microphone, location or screen.`;
  $("others-title").hidden = !others.length;
  $("pause").hidden = !site;
  $("pause").textContent = paused.includes(site) ? "Refuse cookies here again" : "Pause on this site";
  $("clear").disabled = !all.length;
}
$("pause").addEventListener("click", async () => {
  const { paused } = await chrome.storage.local.get({ paused: [] });
  await chrome.storage.local.set({ paused: paused.includes(site) ? paused.filter((s) => s !== site) : [...paused, site] });
  chrome.tabs.reload(tab.id);
  show();
});
$("clear").addEventListener("click", async () => { await chrome.storage.local.set({ uses: [], refused: 0 }); show(); });
chrome.storage.onChanged.addListener(show);
show();
