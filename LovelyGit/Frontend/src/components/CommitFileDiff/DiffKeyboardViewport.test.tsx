// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import { useRef } from "react";
import { expect, it } from "vitest";
import { DiffKeyboardViewport } from "./DiffKeyboardViewport";

it("provides bounded keyboard scrolling without stealing child shortcuts", () => {
	render(<Harness />);
	const viewport = screen.getByRole("region", { name: "File diff" });
	const child = screen.getByRole("button", { name: "Line action" });
	expect(viewport).toHaveAttribute("tabindex", "0");
	expect(viewport).toHaveAttribute(
		"aria-keyshortcuts",
		"ArrowDown ArrowUp PageDown PageUp Home End",
	);
	Object.defineProperties(viewport, {
		clientHeight: { configurable: true, value: 100 },
		scrollHeight: { configurable: true, value: 1_000 },
	});

	expect(fireEvent.keyDown(viewport, { key: "ArrowDown" })).toBe(false);
	expect(viewport.scrollTop).toBe(18);
	fireEvent.keyDown(viewport, { key: "PageDown" });
	expect(viewport.scrollTop).toBe(118);
	fireEvent.keyDown(viewport, { key: "End" });
	expect(viewport.scrollTop).toBe(900);
	fireEvent.keyDown(viewport, { key: "ArrowDown" });
	expect(viewport.scrollTop).toBe(900);
	fireEvent.keyDown(viewport, { key: "Home" });
	expect(viewport.scrollTop).toBe(0);
	fireEvent.keyDown(viewport, { key: "ArrowUp" });
	expect(viewport.scrollTop).toBe(0);
	expect(fireEvent.keyDown(viewport, { ctrlKey: true, key: "End" })).toBe(true);
	expect(fireEvent.keyDown(child, { key: "PageDown" })).toBe(true);
	expect(viewport.scrollTop).toBe(0);
});

function Harness() {
	const viewportRef = useRef<HTMLElement | null>(null);
	return (
		<DiffKeyboardViewport label="File diff" viewportRef={viewportRef}>
			<button type="button">Line action</button>
		</DiffKeyboardViewport>
	);
}
