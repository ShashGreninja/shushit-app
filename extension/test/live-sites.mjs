// Visits real websites in a hidden, empty browser and says what happened to their cookie banners.
//   node extension/test/live-sites.mjs [site ...]     one home page each, a few minutes for all of them
// Which banners show up depends on the country it runs from, and sites change, so this is a look, not a pass or fail.
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { spawn } from "node:child_process";
import { fileURLToPath } from "node:url";

const SITES = process.argv.slice(2).length ? process.argv.slice(2) : `onetrust.com cookiebot.com didomi.io usercentrics.com cookieyes.com complianz.io osano.com iubenda.com cookiehub.com hubspot.com trustarc.com borlabs.io
  spiegel.de zeit.de lemonde.fr lefigaro.fr leboncoin.fr elpais.com corriere.it repubblica.it theguardian.com bbc.com independent.co.uk ikea.com decathlon.fr zalando.de adidas.de siemens.com sap.com philips.com
  booking.com ryanair.com lufthansa.com klm.com stackoverflow.com atlassian.com dropbox.com cisco.com reuters.com bosch.com`.split(/\s+/);
const here = path.dirname(path.dirname(fileURLToPath(import.meta.url)));
const exe = [process.env.BROWSER, "C:/Program Files/Google/Chrome/Application/chrome.exe", "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe"].find((p) => p && fs.existsSync(p));
const profile = fs.mkdtempSync(path.join(os.tmpdir(), "shushit-live-"));
const browser = spawn(exe, ["--headless=new", "--remote-debugging-pipe", "--enable-unsafe-extension-debugging", `--user-data-dir=${profile}`, "--no-first-run", "--mute-audio", "--disable-background-timer-throttling", "--disable-renderer-backgrounding", "--disable-backgrounding-occluded-windows", "--window-size=1300,900", "about:blank"], { stdio: ["ignore", "ignore", "ignore", "pipe", "pipe"] });
let id = 0, rest = "";
const waiting = new Map(), sleep = (ms) => new Promise((done) => setTimeout(done, ms));
browser.stdio[4].on("data", (data) => {
  rest += data;
  for (let k; (k = rest.indexOf("\0")) >= 0; rest = rest.slice(k + 1)) { const m = JSON.parse(rest.slice(0, k)), w = waiting.get(m.id); if (w) { waiting.delete(m.id); m.error ? w.no(new Error(m.error.message)) : w.yes(m.result); } }
});
const send = (method, params = {}, sessionId) => new Promise((yes, no) => { waiting.set(++id, { yes, no }); browser.stdio[3].write(JSON.stringify({ id, method, params, sessionId }) + "\0"); });
const limit = (promise, ms) => Promise.race([promise, sleep(ms).then(() => { throw new Error("took too long"); })]);

// Anything that still looks like a cookie notice, including the ones in frames the page can only see from outside
const LEFT = `(()=>{const seen=e=>{const b=e.getBoundingClientRect(),s=getComputedStyle(e);return b.width>200&&b.height>40&&b.bottom>0&&b.top<innerHeight&&s.visibility!=="hidden"&&s.display!=="none"&&s.opacity!=="0"};
const all=[...document.querySelectorAll("div,section,aside,dialog,iframe,form")].concat(...[...document.querySelectorAll("*")].filter(e=>e.shadowRoot).map(e=>[...e.shadowRoot.querySelectorAll("div,section,dialog")]));
const hit=all.find(e=>seen(e)&&(e.tagName==="IFRAME"?/sp_message|consent|privacy|cmp/i.test(e.id+e.title+e.src):/fixed|sticky/.test(getComputedStyle(e).position)&&/cookie|consent|datenschutz/i.test(e.innerText||"")&&(e.innerText||"").length<4000));
return hit?(hit.tagName.toLowerCase()+(hit.id?"#"+hit.id:"")+(hit.className&&hit.className.trim?"."+hit.className.trim().split(/\\s+/)[0]:"")).slice(0,60):""})()`;
const KNOWN = `[["OneTrust","#onetrust-consent-sdk"],["Cookiebot","#CybotCookiebotDialog"],["Didomi","#didomi-host"],["Usercentrics","#usercentrics-root,#usercentrics-cmp-ui"],["CookieYes",".cky-consent-container"],["Complianz",".cmplz-cookiebanner"],["Osano",".osano-cm-window"],["Klaro",".klaro"],["iubenda","#iubenda-cs-banner"],["CookieHub",".ch2"],["HubSpot","#hs-eu-cookie-confirmation"],["TrustArc","#truste-consent-track"],["Quantcast",".qc-cmp2-container"],["Borlabs","#BorlabsCookieBox,#BorlabsDialogRoot"],["Sourcepoint","[id^=sp_message_container]"],["Ryanair","#cookie-popup-with-overlay"]].filter(([,s])=>document.querySelector(s)).map(([n])=>n).join("+")`;

async function visit(site) {
  let targetId;
  try {
    targetId = (await send("Target.createTarget", { url: "https://www." + site.replace(/^www\./, "") + "/" })).targetId;
    const { sessionId } = await send("Target.attachToTarget", { targetId, flatten: true });
    const run = async (expression) => (await limit(send("Runtime.evaluate", { expression, returnByValue: true }, sessionId), 5000)).result.value;
    for (let i = 0; i < 40 && !(await run("location.href !== 'about:blank' && document.readyState === 'complete'").catch(() => false)); i++) await sleep(500);
    await sleep(9000);
    const tool = await run(KNOWN), left = await run(LEFT), title = await run("document.title");
    return { site, tool, left, title: (title || "").slice(0, 40) };
  } catch (error) { return { site, error: error.message }; }
  finally { if (targetId) await send("Target.closeTarget", { targetId }).catch(() => {}); }
}

try {
  const { id: extension } = await send("Extensions.loadUnpacked", { path: here });
  const { targetId } = await send("Target.createTarget", { url: `chrome-extension://${extension}/popup.html` });
  const { sessionId } = await send("Target.attachToTarget", { targetId, flatten: true });
  await sleep(800);
  const popup = async (expression) => (await send("Runtime.evaluate", { expression, awaitPromise: true, returnByValue: true }, sessionId)).result.value;
  // Which site it was is only in the extension's own messages. A frame that vanished sends none, so those also count by what is left
  await popup(`window.refused=new Set();chrome.runtime.onMessage.addListener((m,s)=>{if(m.type==="refused"&&s.tab)window.refused.add(new URL(s.tab.url).hostname.replace(/^www\\./,""))});1`);
  const queue = [...SITES], results = [];
  await Promise.all(Array.from({ length: 6 }, async () => { while (queue.length) results.push(await visit(queue.shift())); }));
  const refused = JSON.parse(await popup("JSON.stringify([...window.refused])"));
  const words = (r) => r.error ? "didn't load: " + r.error : refused.some((h) => h === r.site || h.endsWith("." + r.site) || r.site.endsWith("." + h)) ? "refused" : r.left ? "STILL THERE " + r.left : r.tool ? "tool there, no banner" : "no banner seen";
  for (const r of results.sort((a, b) => words(a).localeCompare(words(b)))) console.log(r.site.padEnd(22), (r.tool || "").padEnd(13), words(r).padEnd(60), r.title || "");
  console.log(`${refused.length} refused, ${results.filter((r) => words(r).startsWith("STILL")).length} still there, ${results.filter((r) => r.error).length} didn't load, of ${results.length}`);
  console.log("counted by the extension: " + (await popup("chrome.storage.local.get({refused:0}).then(s=>s.refused)")));
  console.log("refused on: " + refused.join(" "));
} catch (error) { console.error("FAILED", error); process.exitCode = 1; }
await Promise.race([send("Browser.close").catch(() => {}), sleep(3000)]);
await sleep(1000);
try { fs.rmSync(profile, { recursive: true, force: true }); } catch { /* the browser is still letting go */ }
process.exit();
