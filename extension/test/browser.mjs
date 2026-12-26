// Loads the extension into a separate, hidden browser with a made-up camera and microphone.
//   node extension/test/browser.mjs [folder for a picture of the popup]
import http from "node:http";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { spawn } from "node:child_process";
import { fileURLToPath } from "node:url";
import assert from "node:assert/strict";

const here = path.dirname(path.dirname(fileURLToPath(import.meta.url)));
const page = (inner) => `<!doctype html><title>t</title><body><script>window.pressed="";addEventListener("click",e=>window.pressed+=e.target.id+" ",true)</script>${inner}`;
const bye = (id) => `onclick="document.getElementById('${id}').remove()"`;
const pages = {
  "/onetrust": page(`<div id="onetrust-banner-sdk"><button id="onetrust-accept-btn-handler">Accept</button><button id="onetrust-reject-all-handler" ${bye("onetrust-banner-sdk")}>Reject</button></div>`),
  "/late": page(`<script>setTimeout(()=>document.body.insertAdjacentHTML("beforeend",\`<div id="CybotCookiebotDialog"><button id="CybotCookiebotDialogBodyButtonDecline" ${bye("CybotCookiebotDialog")}>No</button></div>\`),2000)</script>`),
  "/deeper": page(`<div id="onetrust-banner-sdk"><button id="onetrust-accept-btn-handler">Accept</button><button id="onetrust-pc-btn-handler" onclick="more.hidden=false">Settings</button></div><div id="more" hidden><button class="ot-pc-refuse-all-handler" id="refuse" ${bye("onetrust-banner-sdk")}>Reject all</button></div>`),
  "/unknown": page(`<div id="cookie-popup">Cookies? <button id="yes">Accept all</button><button id="no">Reject all</button></div>`),
  "/noreject": page(`<div id="onetrust-banner-sdk"><button id="onetrust-accept-btn-handler">Accept</button></div>`),
  "/stubborn": page(`<div id="onetrust-banner-sdk"><button id="onetrust-reject-all-handler">Reject</button></div>`),
  "/plain": page("Nothing here"),
};
const server = http.createServer((q, r) => { r.setHeader("content-type", "text/html"); r.end(pages[q.url] || ""); }).listen(0, "127.0.0.1");
await new Promise((done) => server.on("listening", done));
const origin = `http://localhost:${server.address().port}`;

const exe = [process.env.BROWSER, "C:/Program Files/Google/Chrome/Application/chrome.exe", "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe"].find((p) => p && fs.existsSync(p));
const profile = fs.mkdtempSync(path.join(os.tmpdir(), "shushit-ext-"));
const browser = spawn(exe, ["--headless=new", "--remote-debugging-pipe", "--enable-unsafe-extension-debugging", `--user-data-dir=${profile}`, "--no-first-run",
  "--use-fake-device-for-media-stream", "--use-fake-ui-for-media-stream", "about:blank"], { stdio: ["ignore", "ignore", "ignore", "pipe", "pipe"] });

let id = 0, rest = "";
const waiting = new Map();
browser.stdio[4].on("data", (data) => {
  rest += data;
  for (let k; (k = rest.indexOf("\0")) >= 0; rest = rest.slice(k + 1)) {
    const m = JSON.parse(rest.slice(0, k)), w = waiting.get(m.id);
    if (!w) continue;
    waiting.delete(m.id);
    if (m.error) w.no(new Error(m.error.message)); else w.yes(m.result);
  }
});
const send = (method, params = {}, sessionId) => new Promise((yes, no) => {
  waiting.set(++id, { yes, no });
  browser.stdio[3].write(JSON.stringify({ id, method, params, sessionId }) + "\0");
});
const sleep = (ms) => new Promise((done) => setTimeout(done, ms));
async function open(url) {
  const { targetId } = await send("Target.createTarget", { url });
  const { sessionId } = await send("Target.attachToTarget", { targetId, flatten: true });
  const run = async (expression) => {
    const r = await send("Runtime.evaluate", { expression, awaitPromise: true, returnByValue: true, userGesture: true }, sessionId);
    if (r.exceptionDetails) throw new Error(r.exceptionDetails.exception?.description || r.exceptionDetails.text);
    return r.result.value;
  };
  return { targetId, sessionId, run };
}
async function until(what, check) {
  for (let i = 0; i < 40; i++, await sleep(250)) if (await check()) return console.log("ok   " + what);
  throw new Error("never happened: " + what);
}

try {
  console.log((await send("Browser.getVersion")).product);
  const { id: extension } = await send("Extensions.loadUnpacked", { path: here });
  const popup = await open(`chrome-extension://${extension}/popup.html`);
  await sleep(500);
  const saved = () => popup.run("chrome.storage.local.get({uses:[],refused:0})");

  let count = 0;
  for (const [where, pressed] of [["/onetrust", "onetrust-reject-all-handler"], ["/late", "CybotCookiebotDialogBodyButtonDecline"], ["/deeper", "onetrust-pc-btn-handler refuse"]]) {
    const tab = await open(origin + where);
    await until("refuses " + where, async () => (await tab.run("window.pressed || ''")).trim() === pressed && (await saved()).refused === count + 1);
    count++;
    await send("Target.closeTarget", { targetId: tab.targetId });
  }
  for (const [where, pressed] of [["/unknown", ""], ["/noreject", ""], ["/stubborn", "onetrust-reject-all-handler"]]) {
    const tab = await open(origin + where);
    await sleep(4000);
    assert.equal((await tab.run("window.pressed || ''")).trim(), pressed);
    assert.equal((await saved()).refused, count);
    console.log("ok   doesn't count " + where);
    await send("Target.closeTarget", { targetId: tab.targetId });
  }

  const tab = await open(origin + "/plain");
  await sleep(600);
  await tab.run("navigator.mediaDevices.getUserMedia({audio:true,video:true}).then(s=>{window.s=s;return s.getTracks().length})");
  const state = async () => (await saved()).uses.map((u) => u.site + " " + u.what + (u.ended ? " over" : " on")).sort().join(", ");
  await until("notices the camera and microphone", async () => (await state()) === "localhost camera on, localhost microphone on");
  await tab.run("s.getVideoTracks()[0].stop()");
  await until("notices the camera stopping", async () => (await state()) === "localhost camera over, localhost microphone on");
  await send("Browser.grantPermissions", { origin, permissions: ["geolocation"] });
  await send("Emulation.setGeolocationOverride", { latitude: 1, longitude: 1, accuracy: 1 }, tab.sessionId);
  assert.equal(await tab.run("new Promise((y,n)=>navigator.geolocation.getCurrentPosition(p=>y(p.coords.latitude),e=>n(new Error(e.message))))"), 1);
  await until("notices the location, and the page still gets it", async () => (await state()).includes("location over"));
  assert.equal(await tab.run("navigator.mediaDevices.getUserMedia({}).catch(e=>e.name)"), "TypeError");
  console.log("ok   errors reach the page unchanged");

  if (process.argv[2]) {
    await send("Emulation.setDeviceMetricsOverride", { width: 340, height: 420, deviceScaleFactor: 2, mobile: false }, popup.sessionId);
    const { data } = await send("Page.captureScreenshot", {}, popup.sessionId);
    fs.writeFileSync(path.join(process.argv[2], "popup.png"), Buffer.from(data, "base64"));
  }
  await send("Page.navigate", { url: origin + "/onetrust" }, tab.sessionId);
  await until("leaving the page ends the microphone", async () => !(await state()).includes(" on"));
  await popup.run("document.getElementById('clear').click()");
  await until("history can be cleared", async () => (await saved()).uses.length === 0);
  console.log("all passed");
} catch (error) {
  console.error("FAILED", error);
  process.exitCode = 1;
}
await Promise.race([send("Browser.close").catch(() => {}), sleep(3000)]);
server.close();
await sleep(1000);
try { fs.rmSync(profile, { recursive: true, force: true }); } catch { /* the browser is still letting go */ }
process.exit();
