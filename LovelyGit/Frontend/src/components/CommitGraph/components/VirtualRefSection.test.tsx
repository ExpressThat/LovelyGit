// @vitest-environment jsdom

import { render } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import type { RefsAccordionActions } from "./RefsAccordion";
import type { RefPanelSection } from "./RefsPanelData";
import { VirtualRefSection } from "./VirtualRefSection";

vi.mock("@tanstack/react-virtual", () => ({
	useVirtualizer: () => ({
		getTotalSize: () => 32,
		getVirtualItems: () => [],
	}),
}));

describe("VirtualRefSection", () => {
	it("owns vertical scrolling without exposing horizontal overflow", () => {
		const { container } = render(
			<VirtualRefSection
				actions={{} as RefsAccordionActions}
				section={
					{
						count: 1,
						items: [],
						kind: "Local",
						label: "Branches",
						limit: null,
						limitReached: false,
						loadedCount: 1,
					} satisfies RefPanelSection
				}
			/>,
		);

		expect(container.firstChild).toHaveClass(
			"overflow-x-hidden",
			"overflow-y-auto",
		);
	});
});
