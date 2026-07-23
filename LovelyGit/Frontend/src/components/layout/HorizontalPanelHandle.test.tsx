// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { HorizontalPanelHandle } from "./HorizontalPanelHandle";

describe("HorizontalPanelHandle", () => {
	it("supports precise keyboard resizing", () => {
		const onResizeBy = vi.fn();
		render(
			<HorizontalPanelHandle
				label="Resize refs panel"
				onPointerDown={vi.fn()}
				onResizeBy={onResizeBy}
				side="right"
			/>,
		);

		const handle = screen.getByRole("button", { name: "Resize refs panel" });
		expect(handle).toHaveClass("w-[32px]", "-right-[16px]");
		expect(handle).toHaveAttribute("aria-keyshortcuts", "ArrowLeft ArrowRight");
		expect(handle).toHaveAttribute(
			"title",
			"Resize refs panel. Use Left and Right Arrow keys to resize.",
		);
		expect(handle.querySelector("span")).not.toHaveClass(
			"group-hover:bg-primary",
		);
		expect(fireEvent.keyDown(handle, { key: "ArrowLeft" })).toBe(false);
		expect(fireEvent.keyDown(handle, { key: "ArrowRight" })).toBe(false);
		expect(onResizeBy).toHaveBeenNthCalledWith(1, -16);
		expect(onResizeBy).toHaveBeenNthCalledWith(2, 16);
	});

	it("does not consume unrelated keys", () => {
		const onResizeBy = vi.fn();
		render(
			<HorizontalPanelHandle
				label="Resize details panel"
				onPointerDown={vi.fn()}
				onResizeBy={onResizeBy}
				side="left"
			/>,
		);

		const handle = screen.getByRole("button", {
			name: "Resize details panel",
		});
		expect(handle).toHaveClass("w-[32px]", "-left-[16px]");
		expect(fireEvent.keyDown(handle, { key: "Home" })).toBe(true);
		expect(onResizeBy).not.toHaveBeenCalled();
	});
});
