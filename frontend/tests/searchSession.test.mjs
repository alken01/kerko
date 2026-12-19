import assert from "node:assert/strict";
import test from "node:test";
import { readSearch, resultTab, SearchSession } from "../src/services/searchSession.ts";

test("name pagination keeps the chosen tab even when returning to page one", () => {
  const query = readSearch(new URLSearchParams("emri=ismail"));
  for (const tab of ["rrogat", "targat", "patronazhist"]) {
    assert.equal(resultTab(query, tab), tab);
  }
  assert.equal(resultTab(query), "person");
  assert.equal(resultTab(readSearch(new URLSearchParams("targa=ZZ000ZZ"))), "targat");
  assert.equal(resultTab(readSearch(new URLSearchParams("telefon=06000000"))), "patronazhist");
  assert.equal(readSearch(new URLSearchParams()), null);
});

test("clearing aborts the request and ignores a late successful response", async () => {
  const session = new SearchSession();
  const events = [];
  let signal;
  const pending = session.run(async (s) => {
    signal = s;
    return "stale";
  }, (v) => events.push(v), (e) => events.push(e), () => events.push("done"));
  session.cancel();
  await pending;
  assert.equal(signal.aborted, true);
  assert.deepEqual(events, []);
});

test("a superseded error cannot replace a newer result or stop its loading state", async () => {
  const session = new SearchSession();
  const events = [];
  const record = (event) => events.push(event);
  const old = session.run(async () => { throw new Error("late"); }, record, record, () => record("old"));
  const current = session.run(async () => "new", record, record, () => record("done"));
  await Promise.all([old, current]);
  assert.deepEqual(events, ["new", "done"]);
});

test("late load-more results cannot append to a new log filter", async () => {
  const session = new SearchSession();
  const rows = [];
  const append = (page) => rows.push(...page);
  const oldPage = Promise.withResolvers();
  const old = session.run(() => oldPage.promise, append, assert.fail, () => assert.fail("stale completion"));
  await session.run(async () => ["filtered"], append, assert.fail, () => {});
  oldPage.resolve(["previous"]);
  await old;
  assert.deepEqual(rows, ["filtered"]);
});
