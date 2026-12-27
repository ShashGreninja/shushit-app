import test from "node:test";
import assert from "node:assert/strict";
import { ADVICE, browserName, message, newCopy, send, troubled } from "../link.js";

test("each browser gets its own name", () => {
  assert.equal(browserName("Mozilla/5.0 Chrome/159.0 Safari/537.36"), "chrome");
  assert.equal(browserName("Mozilla/5.0 Chrome/159.0 Safari/537.36 Edg/159.0"), "edge");
  assert.equal(browserName("Mozilla/5.0 Chrome/159.0 Safari/537.36 OPR/120.0"), "opera");
  assert.equal(browserName("Mozilla/5.0 Chrome/159.0 Safari/537.36", true), "brave");
});
test("only the notes are passed on", () => {
  const saved = { uses: [{ site: "a.test", what: "camera", started: 5, ended: 9, extra: 1 }, { site: "b.test", what: "microphone", started: 7 }], refusals: [3], cleared: [4], copy: "0a1b2c3d", forget: ["d.test"], choices: { sites: { "secret.test": {} } }, paused: ["c.test"] };
  assert.deepEqual(message(saved, "chrome"), { browser: "chrome", copy: "0a1b2c3d", uses: [{ site: "a.test", what: "camera", started: 5, ended: 9 }, { site: "b.test", what: "microphone", started: 7 }], refusals: [3], cleared: [4] });
});
test("a copy's name is eight letters the app accepts", () => assert.match(newCopy(), /^[0-9a-f]{8}$/));
test("it knows whether the app took it, and why not", async () => {
  const saved = { uses: [], refusals: [], copy: "0a1b2c3d" };
  assert.equal(await send(saved, async () => ({ ok: true })), null);
  assert.deepEqual(await send(saved, async () => ({ ok: false, why: "save" })), { why: "refused", detail: "The app said no: save" });
  assert.equal((await send(saved, async () => undefined)).why, "refused");
  // Chrome's own words
  for (const [words, why] of [["Specified native messaging host not found.", "missing"], ["Access to the specified native messaging host is forbidden.", "forbidden"], ["Native host has exited.", "stopped"], ["Error when communicating with the native messaging host.", "stopped"]]) {
    const problem = await send(saved, async () => { throw new Error(words); });
    assert.deepEqual(problem, { why, detail: words });
    assert.ok(ADVICE[why]);
  }
});
test("it remembers since when the app was out of reach", () => {
  const first = troubled(null, 5, { why: "missing", detail: "x" });
  assert.equal(first.since, 5);
  assert.equal(troubled(first, 9, { why: "missing", detail: "x" }).since, 5);
  assert.equal(troubled(first, 9, { why: "stopped", detail: "x" }).since, 9);
  assert.equal(troubled(first, 9, null), null);
});
