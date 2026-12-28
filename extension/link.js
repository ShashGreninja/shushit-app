// Passes the notes to the Shushit app on this PC, once people connect the two. The browser starts the app for each message.
export const APP = "com.shushit.app";
export const DEFAULTS = { uses: [], refusals: [], cleared: [], linked: false, copy: "", trouble: null };

export function browserName(agent, brave) { return brave ? "brave" : /\bEdg\//.test(agent) ? "edge" : /\bOPR\//.test(agent) ? "opera" : "chrome"; }

/** Everything the app needs, every time, so a lost message never leaves the two out of step. */
export function message({ uses, refusals, cleared = [], copy }, browser) {
  return { browser, copy, uses: uses.slice(-500).map(({ site, what, started, ended }) => ({ site, what, started, ...(ended ? { ended } : {}) })), refusals: refusals.slice(-500), cleared: cleared.slice(-500) };
}
export const newCopy = () => crypto.randomUUID().slice(0, 8);

/** What the browser means by its error, in one word. */
export const reason = (error) => /not found/i.test(error) ? "missing" : /forbidden/i.test(error) ? "forbidden" : "stopped";

/** What to do about it. */
export const ADVICE = {
  missing: "The browser can't find the app. In the app, open Settings and turn Website names off and on again. Then try once more.",
  forbidden: "The app doesn't know this copy of the extension. Update both, then try again.",
  stopped: "The app was found, but it stopped before it answered. Open it yourself, then try again.",
  refused: "The app answered, but couldn't save this. Its Settings page has a problem log that says why.",
};

/** Nothing when the app took it. Otherwise why not, with the browser's own words for the log. */
export async function send(saved, tell = (m) => chrome.runtime.sendNativeMessage(APP, m)) {
  try {
    const answer = await tell(message(saved, browserName(navigator.userAgent, !!navigator.brave)));
    return answer?.ok === true ? null : { why: "refused", detail: `The app said no: ${answer?.why || "no reason given"}` };
  } catch (error) { return { why: reason(error.message), detail: error.message }; }
}

/** Remembers when it first went wrong, and forgets once it works again. */
export function troubled(before, now, problem) { return problem && { ...problem, since: before?.why === problem.why ? before.since : now }; }
