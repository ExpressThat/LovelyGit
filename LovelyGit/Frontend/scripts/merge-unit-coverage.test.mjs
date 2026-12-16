import assert from "node:assert/strict";
import test from "node:test";
import { reconcileCoverage } from "./merge-unit-coverage.mjs";

const untouched = { s: { 0: 0 }, f: { 0: 0 }, b: { 0: [0, 0] } };
const executed = { ...untouched, s: { 0: 1 } };

test("merges all hits and counts files never executed exactly once", () => {
	const first = { a: untouched, b: executed, c: untouched, d: executed };
	const second = { a: executed, b: untouched, c: untouched, d: executed };
	for (const maps of [
		[first, second],
		[second, first],
	]) {
		const merged = reconcileCoverage(maps);
		for (const key of ["a", "b", "c", "d"]) {
			const files = merged.flatMap((map) => (map[key] ? [map[key]] : []));
			assert.deepEqual(
				files,
				{
					a: [executed],
					b: [executed],
					c: [untouched],
					d: [executed, executed],
				}[key],
			);
		}
	}
});

test("retains branch-only and function-only counters", () => {
	const branch = { ...untouched, b: { 0: [0, 1] } };
	const fn = { ...untouched, f: { 0: 1 } };
	const merged = reconcileCoverage([{ file: branch }, { file: fn }]);
	assert.deepEqual(
		merged.filter((map) => map.file),
		[{ file: branch }, { file: fn }],
	);
});

test("rejects missing coverage instead of accepting a partial result", () => {
	for (const invalid of [null, undefined, {}]) {
		assert.throws(
			() => reconcileCoverage([{ a: executed }, invalid]),
			/Missing shard coverage/,
		);
	}
});
