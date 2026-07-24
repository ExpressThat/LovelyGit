// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import type { CommitFileDiffLine } from "@/generated/types";
import { SideBySideRow } from "./SideBySideRow";

describe("SideBySideRow partial-stage controls", () => {
	it("labels inserted and deleted gutters without relying on diff colors", () => {
		const { rerender } = render(
			<SideBySideRow line={line} scrollLeft={0} side="new" wrapLines={false} />,
		);

		expect(screen.getByText("Inserted line")).toHaveClass("sr-only");
		expect(screen.getByText("+")).toHaveAttribute("aria-hidden", "true");

		rerender(
			<SideBySideRow line={line} scrollLeft={0} side="old" wrapLines={false} />,
		);

		expect(screen.getByText("Deleted line")).toHaveClass("sr-only");
		expect(screen.getByText("-")).toHaveAttribute("aria-hidden", "true");
	});

	it("does not mark unchanged context as inserted or deleted", () => {
		render(
			<SideBySideRow
				line={{ ...line, changeType: "Unchanged" }}
				scrollLeft={0}
				side="new"
				wrapLines={false}
			/>,
		);

		expect(screen.queryByText("Inserted line")).not.toBeInTheDocument();
		expect(screen.queryByText("Deleted line")).not.toBeInTheDocument();
	});

	it("keeps individual-line and whole-hunk actions distinct", async () => {
		const user = userEvent.setup();
		const onLine = vi.fn();
		const onHunk = vi.fn();
		render(
			<SideBySideRow
				hunkAction={{ kind: "stage", lines: [line], onClick: onHunk }}
				line={line}
				lineAction={{ kind: "stage", onClick: onLine }}
				scrollLeft={0}
				side="new"
				wrapLines={false}
			/>,
		);

		await user.click(
			screen.getByRole("button", { name: "Stage replacement at line 1" }),
		);
		await user.click(
			screen.getByRole("button", {
				name: "Stage hunk starting at line 1, 1 changed row",
			}),
		);

		expect(onLine).toHaveBeenCalledWith(line);
		expect(onHunk).toHaveBeenCalledWith([line]);
	});

	it("disables both actions while an index mutation is active", () => {
		render(
			<SideBySideRow
				hunkAction={{ kind: "unstage", lines: [line], onClick: vi.fn() }}
				isLineActionBusy
				line={line}
				lineAction={{ kind: "unstage", onClick: vi.fn() }}
				scrollLeft={0}
				side="new"
				wrapLines={false}
			/>,
		);

		expect(
			screen.getByRole("button", { name: "Unstage replacement at line 1" }),
		).toBeDisabled();
		expect(
			screen.getByRole("button", {
				name: "Unstage hunk starting at line 1, 1 changed row",
			}),
		).toBeDisabled();
	});
});

const line: CommitFileDiffLine = {
	changeSpans: [],
	changeType: "Modified",
	newChangeSpans: [],
	newLineNumber: 1,
	newSyntaxSpans: [],
	newText: "new",
	oldChangeSpans: [],
	oldLineNumber: 1,
	oldSyntaxSpans: [],
	oldText: "old",
	syntaxSpans: [],
	text: "new",
};
