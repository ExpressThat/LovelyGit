// @vitest-environment jsdom

import { render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { SlidingDetailsPanel } from "./SlidingDetailsPanel";

vi.mock("@/lib/settings/settingsStore", () => ({
	setSetting: vi.fn(),
	useSetting: () => 440,
}));

describe("SlidingDetailsPanel", () => {
	it("opens at the persisted pixel width with an accessible splitter", async () => {
		render(
			<SlidingDetailsPanel isOpen onClose={vi.fn()} title="Commit details">
				<p>Details</p>
			</SlidingDetailsPanel>,
		);

		const splitter = screen.getByRole("button", {
			name: "Resize details panel",
		});
		const aside = splitter.closest("aside");
		expect(aside).not.toBeNull();
		await waitFor(() => expect(aside).toHaveStyle({ flexBasis: "440px" }));
		expect(screen.getByText("Details")).toBeInTheDocument();
		expect(aside).toHaveClass(
			"min-w-80",
			"shrink",
			"max-[1000px]:absolute",
			"max-[1000px]:inset-0",
		);
		expect(aside).not.toHaveClass("overflow-hidden");
		expect(
			screen.getByText("Details").parentElement?.parentElement,
		).toHaveClass("w-full", "min-w-0", "overflow-hidden");
	});

	it("stays mounted but hidden behind a compact drill-in", () => {
		render(
			<SlidingDetailsPanel
				isCoveredOnCompact
				isOpen
				onClose={vi.fn()}
				title="Working changes"
			>
				<p>Preserved panel state</p>
			</SlidingDetailsPanel>,
		);

		const aside = screen.getByText("Preserved panel state").closest("aside");
		expect(aside).toHaveClass(
			"max-[1000px]:invisible",
			"max-[1000px]:pointer-events-none",
		);
	});
});
