import { latest, when } from "./log.js";
import { ADVICE, DEFAULTS, newCopy, send } from "./link.js";
import { NOTHING, THINGS, apply, choose, next } from "./access.js";

const $ = (id) => document.getElementById(id);
// Its tests open it as an ordinary tab, and name the page it should be about
const about = new URLSearchParams(location.search).get("about");
const [tab] = about ? [{ url: about }] : await chrome.tabs.query({ active: true, currentWindow: true });
const site = tab && /^https?:/.test(tab.url || "") ? new URL(tab.url).hostname : null;

async function show() {
  const { uses, refused, paused, choices, linked, forget, trouble } = await chrome.storage.local.get({ uses: [], refused: 0, paused: [], choices: NOTHING, linked: false, forget: [], trouble: null });
  $("cookies").hidden = !site;
  turn($("forget"), "Clear this site when I leave", forget.includes(site));
  turn($("pause"), "Refuse cookie banners on this site", !paused.includes(site));
  $("link").textContent = linked ? (trouble ? "Reconnect to the app" : "Disconnect from the app") : "Connect to the app";
  if (linked && trouble) { $("link-note").textContent = `The app has missed what happened since ${new Date(trouble.since).toLocaleString([], { dateStyle: "medium", timeStyle: "short" })}. ${ADVICE[trouble.why]}`; $("link-note").hidden = false; }
  $("refused").textContent = refused ? `${refused} cookie banner${refused === 1 ? "" : "s"} refused` : "No cookie banners refused yet";
  const all = latest(uses), here = all.filter((u) => u.site === site), others = all.filter((u) => u.site !== site).slice(0, 6);
  const fill = (list, items, words) => list.replaceChildren(...items.map((u) => {
    const row = document.createElement("li"), a = document.createElement("span"), b = document.createElement("span");
    a.textContent = words(u); b.textContent = when(u, Date.now()); row.append(a, b); row.classList.toggle("now", !u.ended);
    return row;
  }));
  $("here").replaceChildren(...(site ? [...THINGS, "screen"] : []).filter((what) => what !== "screen" || here.some((u) => u.what === what)).map((what) => row(what, here.find((u) => u.what === what))));
  $("every").replaceChildren(...THINGS.map((what) => everywhere(what, choices)));
  for (const what of site ? THINGS : []) setting(what).then((now) => label($("here-" + what), site, what, now));
  fill($("others"), others, (u) => `${u.site}, ${u.what}`);
  $("here-title").hidden = !site;
  $("here-title").textContent = site;
  $("others-title").hidden = !others.length;
  $("clear").disabled = !all.length;
}
const name = (what) => what[0].toUpperCase() + what.slice(1);
const allowed = () => chrome.permissions.contains({ permissions: ["contentSettings"] });

/** What the browser does when this site asks. Unknown until people let the extension look. */
async function setting(what) { return (await allowed()) ? (await chrome.contentSettings[what].get({ primaryUrl: tab.url })).setting : "ask"; }

function row(what, use) {
  const item = document.createElement("li"), words = document.createElement("div"), small = document.createElement("small");
  words.append(name(what), small);
  small.textContent = use ? when(use, Date.now()) : what === "notifications" ? "" : "Not used";
  item.classList.toggle("now", !!use && !use.ended);
  item.append(words);
  if (what === "screen") return item;
  const button = document.createElement("button");
  button.id = "here-" + what;
  label(button, site, what, "ask");
  item.append(button);
  return item;
}
function label(button, where, what, now) {
  if (!button) return;
  const blocked = now === "block";
  button.textContent = blocked ? "Blocked" : "Block";
  button.setAttribute("aria-pressed", blocked);
  button.setAttribute("aria-label", `Block ${what} ${where ? "on " + where : "on every site"}`);
  button.onclick = () => press(where, what, !blocked);
}
function everywhere(what, choices) {
  const item = document.createElement("li"), button = document.createElement("button");
  item.append(name(what), button);
  button.id = "every-" + what;
  label(button, null, what, choices.everywhere[what] || "ask");
  return item;
}
function turn(button, what, on) { button.textContent = on ? "On" : "Off"; button.setAttribute("aria-pressed", on); button.setAttribute("aria-label", what); }
function say(text) { $("note").textContent = text; $("note").hidden = !text; }

// One press at a time, each starting from what the one before it saved
let presses = Promise.resolve();
async function press(where, what, block) {
  // Chrome only shows its question straight after a click, so it has to come first
  if (!(await chrome.permissions.request({ permissions: ["contentSettings"] }))) return say("Shushit needs that permission to block things for you.");
  presses = presses.then(async () => {
    const { choices } = await chrome.storage.local.get({ choices: NOTHING });
    const now = where ? await setting(what) : choices.everywhere[what] || "ask";
    // An earlier press already did it
    if ((now === "block") === block) return show();
    const changed = choose(choices, where, what, where ? next(choices, where, what, now) : block ? "block" : null);
    await apply(changed);
    await chrome.storage.local.set({ choices: changed });
    say(block ? "Blocked from the next time a site asks. This overrides what you allowed in the browser before." : "");
  }).catch((error) => say("The browser didn't accept that: " + error.message));
}

$("pause").addEventListener("click", async () => {
  const { paused } = await chrome.storage.local.get({ paused: [] });
  await chrome.storage.local.set({ paused: paused.includes(site) ? paused.filter((s) => s !== site) : [...paused, site] });
  chrome.tabs.reload(tab.id);
  show();
});
$("clear").addEventListener("click", async () => { await chrome.storage.local.set({ uses: [], refused: 0, refusals: [], cleared: [] }); show(); });
$("forget").addEventListener("click", async () => {
  const words = (text) => { $("leave-note").textContent = text; $("leave-note").hidden = !text; };
  const { forget } = await chrome.storage.local.get({ forget: [] });
  if (forget.includes(site)) { await chrome.storage.local.set({ forget: forget.filter((s) => s !== site) }); return words(""); }
  if (!(await chrome.permissions.request({ permissions: ["browsingData"] }))) return words("Shushit needs that permission to clear a site.");
  await chrome.storage.local.set({ forget: [...forget, site] });
  words("Its cookies and stored data go when you close its last tab. That signs you out too, and can't take back what the site already saw.");
});
$("link").addEventListener("click", async () => {
  const words = (text) => { $("link-note").textContent = text; $("link-note").hidden = !text; };
  const { linked, trouble } = await chrome.storage.local.get({ linked: false, trouble: null });
  if (linked && !trouble) { await chrome.storage.local.set({ linked: false }); return words("The app keeps what it has for up to 30 days, or until you turn off website names there."); }
  if (!(await chrome.permissions.request({ permissions: ["nativeMessaging"] }))) return words("Shushit needs that permission to reach the app.");
  const saved = await chrome.storage.local.get(DEFAULTS);
  saved.copy ||= newCopy();
  const problem = await send(saved);
  if (problem) { console.warn("Shushit couldn't reach its app:", problem.detail); return words(ADVICE[problem.why]); }
  await chrome.storage.local.set({ copy: saved.copy, linked: true, trouble: null });
  words("Connected. See its Websites page.");
});
chrome.storage.onChanged.addListener(show);
show();
