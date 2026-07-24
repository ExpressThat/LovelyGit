// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import type { CommitFileDiffLine } from "@/generated/types";
import { CombinedDiff } from "./CombinedDiff";
import { SideBySideDiff } from "./SideBySideDiff";

vi.mock("@tanstack/react-virtual", () => ({
	useVirtualizer: () => ({
		getTotalSize: () => 18,
		getVirtualItems: () => [{ index: 0, key: "row-0", size: 18, start: 0 }],
		measureElement: vi.fn(),
	}),
}));

describe("SideBySideDiff", () => {
	it("renders each visible source cell once while measuring the row", () => {
		const line = diffLine();

		render(
			<SideBySideDiff lines={[{ kind: "line", line }]} wrapLines={false} />,
		);

		expect(
			screen.getByRole("region", { name: "Side-by-side file diff" }),
		).toBeVisible();
		expect(screen.getAllByText("before unique value")).toHaveLength(1);
		expect(screen.getAllByText("after unique value")).toHaveLength(1);
		expect(
			screen.getAllByText(/^[-+]$/).map((element) => element.textContent),
		).toEqual(["-", "+"]);
	});

	it("names the combined diff scroll viewport", () => {
		render(
			<CombinedDiff
				lines={[{ kind: "line", line: diffLine() }]}
				onUnstageLine={vi.fn()}
				wrapLines={false}
			/>,
		);

		expect(
			screen.getByRole("region", { name: "Combined file diff" }),
		).toBeVisible();
		expect(screen.getByText("Unstage")).toBeVisible();
		expect(
			screen.getByRole("button", {
				name: "Unstage replacement at line 7",
			}),
		).toBeVisible();
	});

	it("labels both side-by-side action columns with their direction", () => {
		render(
			<SideBySideDiff
				lines={[{ kind: "line", line: diffLine() }]}
				onStageLine={vi.fn()}
				wrapLines={false}
			/>,
		);

		expect(screen.getAllByText("Stage")).toHaveLength(2);
	});
});

function diffLine(): CommitFileDiffLine {
	return {
		changeSpans: [],
		changeType: "Modified",
		newChangeSpans: [],
		newLineNumber: 7,
		newSyntaxSpans: [],
		newText: "after unique value",
		oldChangeSpans: [],
		oldLineNumber: 7,
		oldSyntaxSpans: [],
		oldText: "before unique value",
		syntaxSpans: [],
		text: "",
	};
}
