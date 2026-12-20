import assert from "node:assert/strict";
import test from "node:test";
import { splitByRelevance } from "../src/lib/relevance.ts";

const rows = Object.freeze([
  { emri: "ÇË", mbiemri: "Test" },
  { emri: "ce", mbiemri: null },
  { emri: null, mbiemri: "Test" },
  { emri: "C_e", mbiemri: "Test" },
  { emri: " Ce", mbiemri: "Test" },
  { emri: "Ce", mbiemri: "Testa" },
].map(Object.freeze));

for (const [label, first, last, expected] of [
  ["first only", "çe", "", [0, 1, 5]],
  ["last only", " ", "Test", [0, 2, 3, 4]],
  ["clean only the query", " C%_\\ë ", "Te\u0001st\u0086", [0]],
  ["prefix is similar", "C", "Test", []],
  ["empty query", "%_", "\\", []],
]) {
  test(label, () => {
    const { exact, similar } = splitByRelevance(rows, first, last);
    assert.deepEqual(exact, expected.map((id) => rows[id]));
    assert.deepEqual(similar, rows.filter((_, id) => !expected.includes(id)));
  });
}

test("duplicate results keep their identity and order", () => {
  const copy = { ...rows[0] };
  const { exact } = splitByRelevance([copy, rows[0], copy], "ce", "Test");
  assert.equal(exact.length, 3);
  assert.equal(exact[0], copy);
  assert.equal(exact[1], rows[0]);
  assert.equal(exact[2], copy);
});
