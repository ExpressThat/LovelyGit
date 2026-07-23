// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import type { WorktreeMutationController } from "../hooks/useWorktreeMutations";
import type { RefsAccordionActions } from "./RefsAccordion";
import { RefsAccordion } from "./RefsAccordion";
import type { RefPanelSection } from "./RefsPanelData";

describe("RefsAccordion", () => {
	it("does not reserve an empty pane when a filter excludes all worktrees", () => {
		render(
			<RefsAccordion
				actions={{} as RefsAccordionActions}
				controller={{} as WorktreeMutationController}
				sections={[section()]}
				worktrees={[]}
			/>,
		);

		expect(
			screen.queryByRole("button", { name: "Worktrees" }),
		).not.toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Branches" })).toHaveAttribute(
			"aria-expanded",
			"true",
		);
		expect(
			screen.queryByRole("button", { name: /^Resize / }),
		).not.toBeInTheDocument();
	});
});

function section(): RefPanelSection {
	return {
		count: 1,
		items: [],
		kind: "Local",
		label: "Branches",
		limit: null,
		limitReached: false,
		loadedCount: 1,
	};
}
