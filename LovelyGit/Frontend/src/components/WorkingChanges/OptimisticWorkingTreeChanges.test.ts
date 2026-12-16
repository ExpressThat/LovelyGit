import { describe, expect, it } from "vitest";
import type {
	WorkingTreeChangedFile,
	WorkingTreeChangesResponse,
} from "@/generated/types";
import {
	applyObservedWorkingTreeChanges,
	countObservedNewPaths,
	shouldApplyObservedWorkingTreeChanges,
} from "./OptimisticWorkingTreeChanges";

describe("applyObservedWorkingTreeChanges", () => {
	it("adds an observed untracked file to an empty state", () => {
		const next = applyObservedWorkingTreeChanges(null, [
			file("deep/path/new.txt", "Added", "Untracked"),
		]);

		expect(next?.untracked.map((change) => change.path)).toEqual([
			"deep/path/new.txt",
		]);
		expect(next?.totalCount).toBe(1);
	});

	it("moves an observed path to its latest group", () => {
		const current = response([file("src/app.ts", "Added", "Untracked")]);
		const next = applyObservedWorkingTreeChanges(current, [
			file("src/app.ts", "Modified", "Unstaged"),
		]);

		expect(next?.untracked).toEqual([]);
		expect(next?.unstaged.map((change) => change.path)).toEqual(["src/app.ts"]);
		expect(next?.totalCount).toBe(1);
		expect(current.unstaged).toEqual([]);
		expect(next?.staged).toBe(current.staged);
		expect(next?.unmerged).toBe(current.unmerged);
	});

	it("removes an observed untracked file when it is deleted", () => {
		const current = response([file("scratch.txt", "Added", "Untracked")]);
		const next = applyObservedWorkingTreeChanges(current, [
			file("scratch.txt", "Deleted", "Unstaged"),
		]);

		expect(next?.untracked).toEqual([]);
		expect(next?.unstaged).toEqual([]);
		expect(next?.totalCount).toBe(0);
	});

	it("removes only an untracked addition when another state shares its path", () => {
		const shared = file("partial.txt", "Added", "Untracked");
		const current = response([shared]);
		current.staged = [file("partial.txt", "Modified", "Staged")];
		current.totalCount = 2;

		const next = applyObservedWorkingTreeChanges(current, [
			file("partial.txt", "Deleted", "Unstaged"),
		]);

		expect(next?.staged).toHaveLength(1);
		expect(next?.untracked).toEqual([]);
		expect(next?.unstaged).toEqual([]);
	});

	it("keeps ordinal path order for subsequent binary searches", () => {
		const current = response([file("beta", "Added", "Untracked")]);
		const next = applyObservedWorkingTreeChanges(current, [
			file("alpha", "Added", "Untracked"),
			file("Zulu", "Added", "Untracked"),
		]);
		expect(next?.untracked.map((entry) => entry.path)).toEqual([
			"Zulu",
			"alpha",
			"beta",
		]);
		expect(current.untracked.map((entry) => entry.path)).toEqual(["beta"]);
		const removed = applyObservedWorkingTreeChanges(next, [
			file("Zulu", "Deleted", "Unstaged"),
		]);
		expect(removed?.untracked.map((entry) => entry.path)).toEqual([
			"alpha",
			"beta",
		]);
		expect(removed?.unstaged).toEqual([]);
	});

	it("removes scattered and duplicate paths without reordering retained entries", () => {
		const current = response(
			["a", "b", "b", "c", "d", "e"].map((path) =>
				file(path, "Added", "Untracked"),
			),
		);
		const next = applyObservedWorkingTreeChanges(current, [
			file("d", "Deleted", "Unstaged"),
			file("b", "Deleted", "Unstaged"),
		]);
		expect(next?.untracked.map((entry) => entry.path)).toEqual(["a", "c", "e"]);
		expect(next?.totalCount).toBe(3);
		expect(current.untracked).toHaveLength(6);
	});

	it("applies a maximum-sized event burst without repeated full-list scans", () => {
		const current = response(
			Array.from({ length: 20_000 }, (_, index) =>
				file(
					`src/${index.toString().padStart(5, "0")}.ts`,
					"Added",
					"Untracked",
				),
			),
		);
		const observed = current.untracked.slice(-25).map((entry) => ({
			...entry,
			group: "Unstaged" as const,
			status: "Modified",
		}));
		const startedAt = performance.now();

		const next = applyObservedWorkingTreeChanges(current, observed);
		const elapsed = performance.now() - startedAt;
		console.info(`Observed 25-of-20k burst: ${elapsed.toFixed(2)} ms`);

		expect(next?.unstaged).toHaveLength(25);
		expect(next?.untracked).toHaveLength(19_975);
		expect(elapsed).toBeLessThan(12);
		expect(current.unstaged).toEqual([]);
		expect(next?.untracked.at(-1)).toBe(current.untracked[19_974]);
		expect(next?.unstaged[0]).toBe(observed[0]);
	});
});

describe("countObservedNewPaths", () => {
	it("counts only paths not already present", () => {
		const current = response([file("existing.txt", "Added", "Untracked")]);

		expect(
			countObservedNewPaths(current, [
				file("existing.txt", "Added", "Untracked"),
				file("new.txt", "Added", "Untracked"),
			]),
		).toBe(1);
	});
});

describe("shouldApplyObservedWorkingTreeChanges", () => {
	it("applies small event batches optimistically", () => {
		expect(
			shouldApplyObservedWorkingTreeChanges([
				file("small.txt", "Modified", "Unstaged"),
			]),
		).toBe(true);
	});

	it("skips large event batches until an authoritative reload", () => {
		const files = Array.from({ length: 26 }, (_, index) =>
			file(`large-${index}.txt`, "Added", "Untracked"),
		);

		expect(shouldApplyObservedWorkingTreeChanges(files)).toBe(false);
	});
});

function response(files: WorkingTreeChangedFile[]): WorkingTreeChangesResponse {
	return {
		isComplete: true,
		staged: [],
		unstaged: [],
		untracked: files,
		unmerged: [],
		totalCount: files.length,
	};
}

function file(
	path: string,
	status: string,
	group: WorkingTreeChangedFile["group"],
): WorkingTreeChangedFile {
	return {
		path,
		oldPath: null,
		status,
		group,
		additions: 0,
		deletions: 0,
		isBinary: false,
	};
}
