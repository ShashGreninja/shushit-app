// Loads the extension into a separate, hidden browser with a made-up camera and microphone.
//   node extension/test/browser.mjs [cookies | uses | leaving | sites | all, which is the first three] [folder for pictures of the popup]
import http from "node:http";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { spawn } from "node:child_process";
import { fileURLToPath } from "node:url";
import assert from "node:assert/strict";

// EXTENSION can name another copy, such as the installed one
const here = process.env.EXTENSION || path.dirname(path.dirname(fileURLToPath(import.meta.url)));
const page = (inner) => `<!doctype html><title>t</title><body><script>window.pressed="";addEventListener("click",e=>window.pressed+=e.target.id+" ",true)</script>${inner}`;
const bye = (id) => `onclick="document.getElementById('${id}').remove()"`;
const pages = {
  "/onetrust": page(`<div id="onetrust-banner-sdk"><button id="onetrust-accept-btn-handler">Accept</button><button id="onetrust-reject-all-handler" ${bye("onetrust-banner-sdk")}>Reject</button></div>`),
  "/late": page(`<script>setTimeout(()=>document.body.insertAdjacentHTML("beforeend",\`<div id="CybotCookiebotDialog"><button id="CybotCookiebotDialogBodyButtonDecline" ${bye("CybotCookiebotDialog")}>No</button></div>\`),2000)</script>`),
  "/deeper": page(`<div id="onetrust-banner-sdk"><button id="onetrust-accept-btn-handler">Accept</button><button id="onetrust-pc-btn-handler" onclick="more.hidden=false">Settings</button></div><div id="more" hidden><button class="ot-pc-refuse-all-handler" id="refuse" ${bye("onetrust-banner-sdk")}>Reject all</button></div>`),
  "/unknown": page(`<div id="cookie-popup">Cookies? <button id="yes">Accept all</button><button id="no">Reject all</button></div>`),
  "/noreject": page(`<div id="onetrust-banner-sdk"><button id="onetrust-accept-btn-handler">Accept</button></div>`),
  "/stubborn": page(`<div id="onetrust-banner-sdk"><button id="onetrust-reject-all-handler">Reject</button></div>`),
  "/frame": page(`<iframe id="f" src="/inside" width="600" height="300"></iframe>`),
  "/inside": `<!doctype html><body><div class="message-container">Cookies? <button class="message-button sp_choice_type_11" onclick="parent.pressed+='yes '">Yes</button><button class="message-button sp_choice_type_13" onclick="parent.pressed+='no ';parent.f.remove()">No</button></div>`,
  "/wall": page(`<iframe id="f" src="/pay" width="600" height="300"></iframe>`),
  "/pay": `<!doctype html><body><div class="message-overlay">Cookies or money? <button class="message-button sp_choice_type_11" onclick="parent.pressed+='yes '">Accept</button><button class="message-button sp_choice_type_9" onclick="parent.pressed+='pay '">Subscribe</button></div>`,
  "/plain": page("Nothing here"),
};
const part = process.argv[2] || "all", pictures = process.argv[3], wants = (name) => part === "all" || part === name;
let signal;
const server = http.createServer((q, r) => { if (q.url === "/plain") signal = q.headers["sec-gpc"]; r.setHeader("content-type", "text/html"); r.end(pages[q.url] || ""); }).listen(0, "127.0.0.1");
await new Promise((done) => server.on("listening", done));
const origin = `http://localhost:${server.address().port}`;

const exe = [process.env.BROWSER, "C:/Program Files/Google/Chrome/Application/chrome.exe", "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe"].find((p) => p && fs.existsSync(p));
const profile = fs.mkdtempSync(path.join(os.tmpdir(), "shushit-ext-"));
const copy = path.join(profile, "extension-copy");
const browser = spawn(exe, ["--headless=new", "--remote-debugging-pipe", "--enable-unsafe-extension-debugging", `--user-data-dir=${profile}`, "--no-first-run",
  "--use-fake-device-for-media-stream", ...(part === "sites" ? [] : ["--use-fake-ui-for-media-stream"]), "about:blank"], { stdio: ["ignore", "ignore", "ignore", "pipe", "pipe"] });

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
  // Side by side with other tests, a page can take a while to start
  for (let i = 0; i < 40 && !(await run(`location.href !== "about:blank" && document.readyState === "complete"`).catch(() => false)); i++) await sleep(100);
  return { targetId, sessionId, run };
}
async function until(what, check) {
  for (let i = 0; i < 80; i++, await sleep(250)) if (await check()) return console.log("ok   " + what);
  throw new Error("never happened: " + what);
}

try {
  console.log((await send("Browser.getVersion")).product);
  // A copy that already has the permission people are asked for, because nobody is here to answer
  fs.cpSync(here, copy, { recursive: true });
  const manifest = JSON.parse(fs.readFileSync(path.join(copy, "manifest.json"), "utf8"));
  manifest.permissions.push(...manifest.optional_permissions);
  delete manifest.optional_permissions;
  fs.writeFileSync(path.join(copy, "manifest.json"), JSON.stringify(manifest));
  const { id: extension } = await send("Extensions.loadUnpacked", { path: copy });
  const popup = await open(`chrome-extension://${extension}/popup.html`);
  await sleep(500);
  const saved = () => popup.run("chrome.storage.local.get({uses:[],refused:0})");

  if (wants("cookies")) {
  let count = 0;
  for (const [where, pressed] of [["/onetrust", "onetrust-reject-all-handler"], ["/late", "CybotCookiebotDialogBodyButtonDecline"], ["/deeper", "onetrust-pc-btn-handler refuse"], ["/frame", "no"]]) {
    const tab = await open(origin + where);
    await until("refuses " + where, async () => (await tab.run("window.pressed || ''")).trim() === pressed && (await saved()).refused === count + 1);
    count++;
    await send("Target.closeTarget", { targetId: tab.targetId });
  }
  for (const [where, pressed] of [["/unknown", ""], ["/noreject", ""], ["/wall", ""], ["/stubborn", "onetrust-reject-all-handler"]]) {
    const tab = await open(origin + where);
    await sleep(4000);
    assert.equal((await tab.run("window.pressed || ''")).trim(), pressed);
    assert.equal((await saved()).refused, count);
    console.log("ok   doesn't count " + where);
    await send("Target.closeTarget", { targetId: tab.targetId });
  }

  }

  if (wants("uses")) {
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
  assert.equal(signal, "1");
  assert.equal(await tab.run("navigator.globalPrivacyControl"), true);
  console.log("ok   sites are told not to sell or share");
  assert.equal(await tab.run("navigator.mediaDevices.getUserMedia({}).catch(e=>e.name)"), "TypeError");
  console.log("ok   errors reach the page unchanged");

  if (pictures) {
    await send("Emulation.setDeviceMetricsOverride", { width: 360, height: 420, deviceScaleFactor: 2, mobile: false }, popup.sessionId);
    const { data } = await send("Page.captureScreenshot", {}, popup.sessionId);
    fs.writeFileSync(path.join(pictures, "popup.png"), Buffer.from(data, "base64"));
  }
  await send("Page.navigate", { url: origin + "/onetrust" }, tab.sessionId);
  await until("leaving the page ends the microphone", async () => !(await state()).includes(" on"));
  await popup.run("document.getElementById('clear').click()");
  await until("history can be cleared", async () => (await saved()).uses.length === 0);
  }

  // On its own, because the flag that answers yes to every camera request also overrides site settings
  if (part === "sites") {
  // The popup, opened as a tab, takes the page address it should be about from its own address
  const about = await open(`chrome-extension://${extension}/popup.html?about=${encodeURIComponent(origin + "/plain")}`);
  await sleep(600);
  const label = (id) => about.run(`document.getElementById("${id}").textContent`);
  const press = (id) => about.run(`document.getElementById("${id}").click()`);
  const page = await open(origin + "/plain");
  const camera = () => page.run("navigator.permissions.query({name:'camera'}).then(p=>p.state)");
  const others = () => page.run("Promise.all(['microphone','geolocation','notifications'].map(name=>navigator.permissions.query({name}).then(p=>p.state))).then(s=>s.join())");
  await sleep(300);
  const before = await camera(), rest = await others();
  assert.notEqual(before, "denied");
  // As if this site had been allowed before, a real request works until it is blocked
  const film = () => page.run("navigator.mediaDevices.getUserMedia({video:true}).then(s=>{s.getTracks().forEach(t=>t.stop());return 'works'},e=>e.name)");
  await about.run(`chrome.contentSettings.camera.set({primaryPattern:"http://localhost:*/*",setting:"allow"})`);
  assert.equal(await film(), "works");
  await about.run("chrome.contentSettings.camera.clear({})");
  await press("here-camera");
  await until("a site can be blocked", async () => (await label("here-camera")) === "Blocked" && (await camera()) === "denied" && (await film()) === "NotAllowedError");
  await press("here-camera");
  await until("and unblocked", async () => (await label("here-camera")) === "Block" && (await camera()) === before);
  await press("every-camera");
  await until("every site can be blocked", async () => (await label("every-camera")) === "Blocked" && (await label("here-camera")) === "Blocked" && (await camera()) === "denied");
  await press("here-camera");
  await until("and one let through", async () => (await label("here-camera")) === "Block" && (await camera()) === "prompt");
  // No pause between these, because people can press the second before the first is done
  await press("here-camera");
  await press("every-camera");
  await until("then nothing is left behind", async () => (await camera()) === before && (await about.run("chrome.storage.local.get('choices').then(s=>JSON.stringify(s.choices))")) === '{"everywhere":{},"sites":{}}');
  const both = () => page.run("Promise.all(['camera','microphone'].map(name=>navigator.permissions.query({name}).then(p=>p.state))).then(s=>s.join())");
  const free = await both();
  await press("here-camera");
  await press("here-microphone");
  await until("two quick presses both count", async () => (await both()) === "denied,denied" && (await label("here-camera")) === "Blocked" && (await label("here-microphone")) === "Blocked");
  await press("here-camera");
  await press("here-camera");
  await press("here-microphone");
  await until("and both can be taken back, even with a double press", async () => (await both()) === free && (await about.run("chrome.storage.local.get('choices').then(s=>JSON.stringify(s.choices))")) === '{"everywhere":{},"sites":{}}');

  assert.equal(await others(), rest);
  console.log("ok   other permissions were left alone");
  if (pictures) {
    await press("every-notifications");
    await sleep(500);
    await send("Emulation.setDeviceMetricsOverride", { width: 360, height: 760, deviceScaleFactor: 2, mobile: false }, about.sessionId);
    const shot = await send("Page.captureScreenshot", {}, about.sessionId);
    fs.writeFileSync(path.join(pictures, "popup-site.png"), Buffer.from(shot.data, "base64"));
  }
  }
  if (wants("leaving")) {
  const about = await open(`chrome-extension://${extension}/popup.html?about=${encodeURIComponent(origin + "/plain")}`);
  await sleep(500);
  const stored = async () => { const t = await open(origin + "/plain"); const r = await t.run("document.cookie + '/' + (localStorage.mark || '')"); await send("Target.closeTarget", { targetId: t.targetId }); return r; };
  const leave = async () => { const t = await open(origin + "/plain"); await t.run("document.cookie='mark=1;max-age=9999'; localStorage.mark='1'"); await sleep(400); await send("Target.closeTarget", { targetId: t.targetId }); await sleep(1200); };
  await leave();
  assert.equal(await stored(), "mark=1/1");
  await about.run("document.getElementById('forget').click()");
  await until("a site can be chosen to be cleared", async () => (await about.run("document.getElementById('forget').textContent")) === "On");
  const other = await open(origin + "/plain");
  await sleep(500);
  await leave();
  assert.equal(await other.run("document.cookie + '/' + localStorage.mark"), "mark=1/1");
  console.log("ok   nothing is cleared while another of its tabs is open");
  await send("Target.closeTarget", { targetId: other.targetId });
  await until("closing the last one clears it", async () => (await about.run("chrome.storage.local.get({cleared:[]}).then(s=>s.cleared.length)")) === 1);
  assert.equal(await stored(), "/");
  if (pictures) {
    await send("Emulation.setDeviceMetricsOverride", { width: 360, height: 860, deviceScaleFactor: 2, mobile: false }, about.sessionId);
    const shot = await send("Page.captureScreenshot", {}, about.sessionId);
    fs.writeFileSync(path.join(pictures, "popup-leaving.png"), Buffer.from(shot.data, "base64"));
  }
  await about.run("document.getElementById('forget').click()");
  await sleep(500);
  await leave();
  assert.equal(await stored(), "mark=1/1");
  console.log("ok   and it can be kept again");
  }

  // Needs the app: extension/test/with-app.ps1 sets it up, and gives the folder its notes go to
  if (part === "app") {
    const notes = () => fs.readdirSync(process.argv[3]).filter((f) => /^sites-(chrome|edge)-[0-9a-f]{8}\.txt$/.test(f)).map((f) => fs.readFileSync(path.join(process.argv[3], f), "utf8")).join("");
    const tab = await open(origin + "/plain");
    await sleep(300);
    await popup.run("document.getElementById('link').click()");
    await until("connects to the app", async () => (await popup.run("document.getElementById('link').textContent")) === "Disconnect from the app");
    await tab.run("navigator.mediaDevices.getUserMedia({video:true}).then(s=>{window.s=s;return 1})");
    await until("the app hears which site has the camera", () => /\|\|Camera\|localhost/.test(notes()));
    await tab.run("s.getTracks()[0].stop()");
    await until("and that it stopped", () => /T[\d:]+\|\d.*\|Camera\|localhost/.test(notes()));
    const refusing = await open(origin + "/onetrust");
    await until("and the cookie banner", () => notes().includes("|refused"));
    await send("Target.closeTarget", { targetId: refusing.targetId });

    // Without this file the browser can't find the app, which is what happens when it isn't registered properly
    const found = path.join(process.argv[3], "browser.json"), button = () => popup.run("document.getElementById('link').textContent"), says = () => popup.run("document.getElementById('link-note').textContent");
    fs.renameSync(found, found + ".away");
    await tab.run("navigator.mediaDevices.getUserMedia({video:true}).then(s=>{window.s=s;return 1})");
    await until("says so when the app can't be found any more", async () => (await button()) === "Reconnect to the app" && /missed what happened since .*can't find the app/.test(await says()));
    await popup.run("document.getElementById('link').click()");
    await sleep(700);
    assert.match(await says(), /turn Website names off and on again/);
    fs.renameSync(found + ".away", found);
    await popup.run("document.getElementById('link').click()");
    await until("and connects again once it's back", async () => (await button()) === "Disconnect from the app");
    await tab.run("s.getTracks()[0].stop()");
    await popup.run("document.getElementById('link').click()");
    await until("and can be disconnected", async () => (await popup.run("document.getElementById('link').textContent")) === "Connect to the app");
    const before = notes();
    await tab.run("navigator.mediaDevices.getUserMedia({video:true}).then(()=>1)");
    await sleep(2500);
    assert.equal(notes(), before);
    console.log("ok   then the app hears nothing more");
  }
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
