import test from "node:test";
import assert from "node:assert/strict";
import { family, left, wipe } from "../leave.js";

test("addresses that share cookies belong together", () => {
  assert.equal(family("news.example.com"), "example.com");
  assert.equal(family("www.example.co.uk"), "example.co.uk");
  assert.equal(family("bbc.co.uk"), "bbc.co.uk");
  assert.equal(family("a.b.example.de"), "example.de");
  assert.equal(family("localhost"), "localhost");
  assert.equal(family("127.0.0.1"), "127.0.0.1");
});
test("a site is left when its last tab goes", () => {
  assert.deepEqual(left(["news.test"], [], ["https://news.test/a"]), { open: ["news.test"], gone: [] });
  assert.deepEqual(left(["news.test"], ["news.test"], ["https://other.test/", "chrome://newtab/"]), { open: [], gone: ["news.test"] });
});
test("but not while a tab that shares its cookies is open", () => assert.deepEqual(left(["www.news.test"], ["www.news.test"], ["https://shop.news.test/"]), { open: ["www.news.test"], gone: [] }));
test("a site that wasn't open is never cleared", () => assert.deepEqual(left(["news.test"], [], []), { open: [], gone: [] }));
test("only that site is cleared", async () => {
  let asked;
  await wipe("www.news.test", async (where, what) => { asked = { where, what }; });
  assert.deepEqual(asked.where.origins, ["https://www.news.test", "http://www.news.test", "https://news.test", "http://news.test"]);
  assert.equal(asked.what.history, undefined);
  assert.equal(asked.what.passwords, undefined);
});
