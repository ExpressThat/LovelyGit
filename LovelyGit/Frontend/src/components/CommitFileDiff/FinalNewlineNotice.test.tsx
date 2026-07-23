// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import type { CommitFileDiffResponse } from "@/generated/types";
import { FinalNewlineNotice } from "./FinalNewlineNotice";

const diff = {
	hasDifferences: true,
	isBinary: false,
	lines: [],
	path: "sample.txt",
	status: "Modified",
	viewMode: "SideBySide",
} as unknown as CommitFileDiffResponse;

describe("FinalNewlineNotice", () => {
	it("labels both affected sides without changing diff rows", () => {
		render(
			<FinalNewlineNotice
				diff={{
					...diff,
					newMissingFinalNewline: true,
					oldMissingFinalNewline: true,
				}}
			/>,
		);

		const notice = screen.getByRole("complementary", {
			name: "Final newline status",
		});
		expect(notice).toHaveTextContent("Before: no newline at end of file");
		expect(notice).toHaveTextContent("After: no newline at end of file");
	});

	it("stays absent for terminated text and binary payloads", () => {
		const { rerender } = render(<FinalNewlineNotice diff={diff} />);
		expect(
			screen.queryByLabelText("Final newline status"),
		).not.toBeInTheDocument();

		rerender(
			<FinalNewlineNotice
				diff={{ ...diff, isBinary: true, newMissingFinalNewline: true }}
			/>,
		);
		expect(
			screen.queryByLabelText("Final newline status"),
		).not.toBeInTheDocument();
	});

	it("shows only the affected side", () => {
		render(
			<FinalNewlineNotice diff={{ ...diff, newMissingFinalNewline: true }} />,
		);

		expect(screen.queryByText(/^Before:/)).not.toBeInTheDocument();
		expect(screen.getByText("After: no newline at end of file")).toBeVisible();
	});
});
