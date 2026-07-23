// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { expect, it, vi } from "vitest";
import { DiffToolbarControls } from "./DiffToolbarControls";

vi.mock("@/lib/settings/settingsStore", () => ({
	setSetting: vi.fn(),
	useSetting: (name: string) =>
		({
			CommitDiffContextLines: 6,
			CommitDiffIgnoreWhitespace: false,
			CommitDiffLineDisplayMode: "Changes",
			CommitDiffViewMode: "SideBySide",
			CommitDiffWrapLines: false,
		})[name],
}));

it("wraps every diff control within the available pane width", () => {
	render(<DiffToolbarControls />);

	const toolbar = screen.getByRole("toolbar", {
		name: "Diff display controls",
	});
	expect(toolbar).toHaveClass("flex-wrap", "overflow-x-hidden");
	expect(toolbar).not.toHaveClass("overflow-x-auto", "h-10");
	expect(
		screen.getByRole("button", { name: "Ignore whitespace" }),
	).toBeVisible();
});
