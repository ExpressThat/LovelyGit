// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import { createRef } from "react";
import { describe, expect, it, vi } from "vitest";
import { CommitGraphHorizontalScrollbar } from "./CommitGraphHorizontalScrollbar";

describe("CommitGraphHorizontalScrollbar", () => {
	it("exposes the wide-lane graph scroller to keyboard users", () => {
		const onScrollLeftChange = vi.fn();
		render(
			<CommitGraphHorizontalScrollbar
				contentWidth={640}
				onScrollLeftChange={onScrollLeftChange}
				scrollerRef={createRef<HTMLDivElement>()}
				scrollLeft={0}
				templateColumns="120px 200px 1fr 80px 140px"
				viewportWidth={200}
			/>,
		);

		const scroller = screen.getByRole("scrollbar", {
			name: "Scroll commit graph lanes horizontally",
		});
		expect(scroller).toHaveAttribute("aria-controls", "commit-graph-history");
		expect(scroller).toHaveAttribute("aria-valuemax", "440");
		expect(scroller).toHaveAttribute("aria-valuenow", "0");
		expect(scroller).toHaveAttribute("aria-valuetext", "0 of 440 pixels");
		expect(scroller).toHaveAttribute("tabindex", "0");
		expect(scroller).toHaveClass("focus-visible:ring-ring");
		expect(scroller.firstElementChild).toHaveStyle({ width: "640px" });

		Object.defineProperty(scroller, "scrollLeft", {
			configurable: true,
			value: 96,
			writable: true,
		});
		fireEvent.scroll(scroller);
		expect(onScrollLeftChange).toHaveBeenCalledWith(96);

		fireEvent.keyDown(scroller, { key: "ArrowRight" });
		expect(onScrollLeftChange).toHaveBeenLastCalledWith(48);
		expect(scroller.scrollLeft).toBe(48);
	});

	it("stays out of the tab order when every lane already fits", () => {
		const onScrollLeftChange = vi.fn();
		render(
			<CommitGraphHorizontalScrollbar
				contentWidth={160}
				onScrollLeftChange={onScrollLeftChange}
				scrollerRef={createRef<HTMLDivElement>()}
				scrollLeft={0}
				templateColumns="120px 200px 1fr 80px 140px"
				viewportWidth={200}
			/>,
		);

		const scroller = screen.getByRole("scrollbar");
		expect(scroller).toHaveAttribute("aria-disabled", "true");
		expect(scroller).toHaveAttribute("aria-valuemax", "0");
		expect(scroller).toHaveAttribute("tabindex", "-1");
		fireEvent.keyDown(scroller, { key: "ArrowRight" });
		expect(onScrollLeftChange).not.toHaveBeenCalled();
	});
});
