import test from "node:test";
import assert from "node:assert/strict";
import { browserName, message, newCopy, send } from "../link.js";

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
test("it knows whether the app took it", async () => {
  const saved = { uses: [], refusals: [], copy: "0a1b2c3d" };
  assert.equal(await send(saved, async () => ({ ok: true })), true);
  assert.equal(await send(saved, async () => ({ ok: false })), false);
  assert.equal(await send(saved, async () => { throw new Error("Specified native messaging host not found."); }), false);
});
