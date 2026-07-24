// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { expect, it, vi } from "vitest";
import { ConflictMergeHeader } from "./ConflictMergeHeader";

it("wraps actions without sacrificing the conflict file identity", () => {
	const fileName =
		"src/an-exceptionally-long/conflicted-file-name-for-compact-layout.ts";
	const { container } = render(
		<ConflictMergeHeader
			conflictCount={8}
			controlsDisabled={false}
			fileName={fileName}
			isBusy={false}
			isExternalOpen={false}
			onClose={vi.fn()}
			onExternalTool={vi.fn()}
			onSave={vi.fn()}
			saveDisabled
		/>,
	);

	expect(container.querySelector("header")).toHaveClass(
		"min-h-12",
		"flex-wrap",
		"overflow-x-auto",
	);
	expect(screen.getByTitle(fileName).parentElement?.parentElement).toHaveClass(
		"min-w-72",
		"flex-1",
	);
	expect(screen.getByTestId("conflict-header-actions")).toHaveClass("shrink-0");
	expect(screen.getByText("8 conflicts")).toBeVisible();
	expect(
		screen.getByRole("button", { name: "Open external merge tool" }),
	).toBeEnabled();
	expect(screen.getByRole("button", { name: "Save & stage" })).toBeDisabled();
	expect(
		screen.getByRole("button", { name: "Close conflict resolver" }),
	).toBeEnabled();
});
