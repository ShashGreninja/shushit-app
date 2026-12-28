import test from "node:test";
import assert from "node:assert/strict";
import { NOTHING, THINGS, apply, choose, next, rules } from "../access.js";

const site = "a.test";

test("choosing changes a copy, and forgetting leaves nothing behind", () => {
  const blocked = choose(NOTHING, site, "camera", "block");
  assert.deepEqual(blocked, { everywhere: {}, sites: { [site]: { camera: "block" } } });
  assert.deepEqual(NOTHING, { everywhere: {}, sites: {} });
  assert.deepEqual(choose(blocked, site, "camera"), NOTHING);
});
test("the button blocks, then puts things back", () => {
  assert.equal(next(NOTHING, site, "camera", "ask"), "block");
  assert.equal(next(NOTHING, site, "camera", "allow"), "block");
  assert.equal(next(choose(NOTHING, site, "camera", "block"), site, "camera", "block"), null);
});
test("a site can be let through a block on every site, and blocked again", () => {
  const all = choose(NOTHING, null, "notifications", "block");
  assert.equal(next(all, site, "notifications", "block"), "ask");
  assert.equal(next(choose(all, site, "notifications", "ask"), site, "notifications", "ask"), null);
});
test("a block made in the browser itself can be lifted for a site", () => assert.equal(next(NOTHING, site, "camera", "block"), "ask"));
test("the browser gets one rule for all, and one per scheme for a site", () => {
  const choices = choose(choose(NOTHING, null, "camera", "block"), site, "camera", "ask");
  assert.deepEqual(rules(choices, "camera"), [
    { primaryPattern: "<all_urls>", setting: "block" },
    { primaryPattern: "http://a.test:*/*", setting: "ask" }, { primaryPattern: "https://a.test:*/*", setting: "ask" }]);
  assert.deepEqual(rules(choices, "location"), []);
});
test("old rules are cleared before new ones are made", async () => {
  const calls = [], settings = Object.fromEntries(THINGS.map((what) => [what, { clear: async () => calls.push("clear " + what), set: async (rule) => calls.push("set " + what + " " + rule.setting) }]));
  await apply(choose(NOTHING, null, "location", "block"), settings);
  assert.deepEqual(calls, ["clear camera", "clear microphone", "clear location", "set location block", "clear notifications"]);
});
