// Passes the notes to the Shushit app on this PC, once people connect the two. The browser starts the app for each message.
export const APP = "com.shushit.app";
export const DEFAULTS = { uses: [], refusals: [], cleared: [], linked: false, copy: "" };

export function browserName(agent, brave) { return brave ? "brave" : /\bEdg\//.test(agent) ? "edge" : /\bOPR\//.test(agent) ? "opera" : "chrome"; }

/** Everything the app needs, every time, so a lost message never leaves the two out of step. */
export function message({ uses, refusals, cleared = [], copy }, browser) {
  return { browser, copy, uses: uses.slice(-500).map(({ site, what, started, ended }) => ({ site, what, started, ...(ended ? { ended } : {}) })), refusals: refusals.slice(-500), cleared: cleared.slice(-500) };
}
export const newCopy = () => crypto.randomUUID().slice(0, 8);

/** True when the app took it. */
export async function send(saved, tell = (m) => chrome.runtime.sendNativeMessage(APP, m)) {
  try { return (await tell(message(saved, browserName(navigator.userAgent, !!navigator.brave))))?.ok === true; } catch { return false; }
}
