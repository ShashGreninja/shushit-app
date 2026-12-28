// Presses the site's own "reject" button, on consent tools it recognises. Everything else is left alone:
// guessing could press "accept". "open" is for tools that keep the reject button one step further in.
const TOOLS = [
  { name: "OneTrust", banner: "#onetrust-banner-sdk", reject: "#onetrust-reject-all-handler, .ot-pc-refuse-all-handler", open: "#onetrust-pc-btn-handler" },
  { name: "Cookiebot", banner: "#CybotCookiebotDialog", reject: "#CybotCookiebotDialogBodyButtonDecline, #CybotCookiebotDialogBodyLevelButtonLevelOptinDeclineAll" },
  { name: "Didomi", banner: "#didomi-notice", reject: "#didomi-notice-disagree-button, .didomi-continue-without-agreeing" },
  { name: "Usercentrics", host: "#usercentrics-root, #usercentrics-cmp-ui", banner: "[data-testid='uc-default-wall'], [data-testid='uc-banner-content'], #uc-main-dialog", reject: "[data-testid='uc-deny-all-button'], #deny, button.uc-deny-button" },
  { name: "CookieYes", banner: ".cky-consent-container:not(.cky-hide)", reject: ".cky-btn-reject" },
  { name: "Complianz", banner: ".cmplz-cookiebanner.cmplz-show", reject: ".cmplz-btn.cmplz-deny" },
  { name: "Osano", banner: ".osano-cm-dialog:not(.osano-cm-dialog--hidden)", reject: ".osano-cm-denyAll, .osano-cm-deny" },
  { name: "Klaro", banner: ".klaro .cookie-notice, .klaro .cookie-modal", reject: ".cm-btn-danger, .cn-decline" },
  { name: "iubenda", banner: "#iubenda-cs-banner", reject: ".iubenda-cs-reject-btn" },
  { name: "CookieHub", banner: ".ch2-dialog.ch2-visible", reject: ".ch2-deny-all-btn" },
  { name: "HubSpot", banner: "#hs-eu-cookie-confirmation", reject: "#hs-eu-decline-button" },
  { name: "TrustArc", banner: "#truste-consent-track", reject: "#truste-consent-required" },
  { name: "Quantcast", banner: ".qc-cmp2-container", reject: ".qc-cmp2-summary-buttons button[aria-label*='DISAGREE'], .qc-cmp2-close-icon[aria-label*='without accepting']" },
  // Sits in a frame of its own. 13 is its number for "reject all", and walls that only sell a subscription don't have one
  { name: "Sourcepoint", banner: ".message-container, .message-overlay", reject: "button.sp_choice_type_13" },
  { name: "Ryanair", banner: "#cookie-popup-with-overlay", reject: "[data-ref='cookie.no-thanks']" },
  { name: "Borlabs", banner: "#BorlabsCookieBox", reject: "a[data-cookie-refuse], .brlbs-btn-accept-only-essential" },
];

function visible(el) {
  if (!el) return false;
  const box = el.getBoundingClientRect(), style = getComputedStyle(el);
  return box.width > 0 && box.height > 0 && style.visibility !== "hidden" && style.display !== "none";
}
function look() {
  for (const tool of TOOLS) {
    const host = tool.host ? document.querySelector(tool.host) : null, root = tool.host ? host && host.shadowRoot : document;
    if (!root || ![...root.querySelectorAll(tool.banner)].some(visible)) continue;
    const press = (selector) => { const button = selector && [...root.querySelectorAll(selector)].find(visible); if (button) button.click(); return !!button; };
    return { tool, press, gone: () => ![...root.querySelectorAll(tool.banner)].some(visible) };
  }
}
const wait = (ms) => new Promise((done) => setTimeout(done, ms));

(async () => {
  const { paused = [] } = await chrome.storage.local.get("paused");
  const parents = location.ancestorOrigins;
  if (paused.includes(parents && parents.length ? new URL(parents[parents.length - 1]).hostname : location.hostname)) return;
  // Banners arrive late, but one that isn't there after ten seconds won't come
  for (let i = 0; i < 20; i++, await wait(500)) {
    const found = look();
    if (!found) continue;
    // A frame that is taken away can't say so itself, but the background notices that it's gone
    const frame = parents && parents.length ? chrome.runtime.connect({ name: "refusing" }) : null, stay = () => frame && frame.postMessage("still here");
    if (!found.press(found.tool.reject)) {
      if (!found.press(found.tool.open)) return stay();
      await wait(900);
      if (!found.press(found.tool.reject)) return stay();
    }
    // Only counts when the banner really went away
    for (let k = 0; k < 6 && !found.gone(); k++) await wait(300);
    stay();
    if (found.gone()) chrome.runtime.sendMessage({ type: "refused", tool: found.tool.name }).catch(() => {});
    return;
  }
})();
