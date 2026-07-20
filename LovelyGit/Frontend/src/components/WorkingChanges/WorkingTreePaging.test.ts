import { describe, expect, it } from "vitest";
import type {
	WorkingTreeChangedFile,
	WorkingTreeChangesPageResponse,
} from "@/generated/types";
import {
	createPagedWorkingTreeChanges,
	mergeWorkingTreePage,
} from "./WorkingTreePaging";

describe("WorkingTreePaging", () => {
	it("keeps working groups distinct while combining their exact total", () => {
		const working = page("Working", [
			file("Unstaged", "changed.txt"),
			file("Untracked", "new.txt"),
			file("Unmerged", "conflict.txt"),
		]);
		const staged = page("Staged", [file("Staged", "ready.txt")]);

		const changes = createPagedWorkingTreeChanges(working, staged);

		expect(changes.isComplete).toBe(false);
		expect(changes.totalCount).toBe(14);
		expect(changes.unstaged[0]?.path).toBe("changed.txt");
		expect(changes.untracked[0]?.path).toBe("new.txt");
		expect(changes.unmerged[0]?.path).toBe("conflict.txt");
		expect(changes.staged[0]?.path).toBe("ready.txt");
	});

	it("replaces only the requested page group", () => {
		const initial = createPagedWorkingTreeChanges(
			page("Working", [file("Unstaged", "old.txt")]),
			page("Staged", [file("Staged", "ready.txt")]),
		);

		const next = mergeWorkingTreePage(
			initial,
			page("Working", [file("Untracked", "next.txt")]),
		);

		expect(next.unstaged).toEqual([]);
		expect(next.untracked[0]?.path).toBe("next.txt");
		expect(next.staged[0]?.path).toBe("ready.txt");
		expect(next.totalCount).toBe(initial.totalCount);
	});
});

function page(
	group: "Working" | "Staged",
	files: WorkingTreeChangedFile[],
): WorkingTreeChangesPageResponse {
	return {
		files,
		group,
		offset: 0,
		snapshotId: "snapshot",
		stagedCount: 4,
		unmergedCount: 2,
		workingCount: 10,
	};
}

function file(
	group: WorkingTreeChangedFile["group"],
	path: string,
): WorkingTreeChangedFile {
	return {
		additions: 0,
		deletions: 0,
		group,
		isBinary: false,
		oldPath: null,
		path,
		status: "Modified",
	};
}
