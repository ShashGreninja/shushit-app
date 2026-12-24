import test from "node:test";
import assert from "node:assert/strict";
import { note, closeSite, latest, when, DAYS } from "../log.js";

const now = 1.8e12, base = { site: "a.test", what: "camera" };

test("a use starts and stops", () => {
  let uses = note([], { ...base, state: "started", now });
  assert.equal(uses[0].ended, undefined);
  uses = note(uses, { ...base, state: "stopped", now: now + 5 });
  assert.deepEqual(uses, [{ ...base, started: now, ended: now + 5 }]);
});
test("a stop without a start changes nothing", () => assert.deepEqual(note([], { ...base, state: "stopped", now }), []));
test("old uses are forgotten", () => assert.equal(note([{ ...base, started: now - DAYS * 864e5 - 1, ended: 1 }], { ...base, state: "used", now }).length, 1));
test("closing a tab ends only that site's uses", () => {
  const uses = closeSite([{ ...base, started: 1 }, { ...base, site: "b.test", started: 1 }], "a.test", 9);
  assert.deepEqual(uses.map((u) => u.ended), [9, undefined]);
});
test("the newest use of each thing is shown", () => {
  const uses = [{ ...base, started: 1 }, { ...base, started: 3 }, { ...base, what: "location", started: 2 }];
  assert.deepEqual(latest(uses).map((u) => u.started), [3, 2]);
});
test("times read naturally", () => {
  const say = (ago) => when({ started: now - ago, ended: 1 }, now);
  assert.equal(when({ started: now }, now), "Using it now");
  assert.deepEqual([0, 6e4, 2 * 36e5, 3 * 864e5].map(say), ["Just now", "1 minute ago", "2 hours ago", "3 days ago"]);
});
