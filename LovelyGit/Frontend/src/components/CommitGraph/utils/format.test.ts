import { describe, expect, it } from "vitest";
import type { CommitGraphRow } from "@/generated/types";
import { datePresentation, formatDate, messagePrefix } from "./format";

describe("commit date formatting", () => {
	it("returns semantic metadata for pre-epoch and boundary dates", () => {
		expect(datePresentation(-1)).toMatchObject({
			dateTime: "1969-12-31T23:59:59.000Z",
			valid: true,
		});
		expect(datePresentation(8_640_000_000_000)).toMatchObject({
			dateTime: "+275760-09-13T00:00:00.000Z",
			valid: true,
		});
	});

	it("uses an explicit label outside JavaScript's supported date range", () => {
		expect(datePresentation(8_640_000_000_001)).toEqual({
			dateTime: null,
			label: "Invalid timestamp",
			valid: false,
		});
		expect(formatDate(Number.POSITIVE_INFINITY)).toBe("Invalid timestamp");
	});
});

describe("messagePrefix", () => {
	it("uses the typed local ref for merge labels", () => {
		const value = row();
		value.commit.refs = [
			{ kind: "Remote", name: "origin/topic", remoteUrl: null },
			{ kind: "Local", name: "topic", remoteUrl: null },
		];

		expect(messagePrefix(value)).toBe("Merge branch 'topic' into seen");
	});

	it("uses the generic merge label without a local ref", () => {
		const value = row();
		value.commit.refs = [
			{ kind: "Remote", name: "origin/topic", remoteUrl: null },
		];

		expect(messagePrefix(value)).toBe("Merge branch into seen");
	});
});

function row(): CommitGraphRow {
	return {
		activeLanesAbove: [],
		activeLanesBelow: [],
		colorIndex: 0,
		commit: {
			author: "Author",
			date: 0,
			email: "author@example.invalid",
			hash: "a".repeat(40),
			message: "Merge subject",
			refs: [],
			signatureKind: "None",
			stats: null,
		},
		edgesAbove: [],
		edgesBelow: [],
		isBranchTip: true,
		isMergeCommit: true,
		lane: 0,
		laneColorsAbove: [],
		laneColorsBelow: [],
		rowIndex: 0,
	};
}
