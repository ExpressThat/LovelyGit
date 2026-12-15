// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { useCommitGraphViewport } from "../hooks/useCommitGraphViewport";
import { CommitGraphHeader } from "./CommitGraphHeader";

function Table() {
	const viewport = useCommitGraphViewport({
		ensureRangeLoaded: () => {},
		laneCount: 3,
		repositoryId: "fixture",
		totalRows: 20,
	});
	return (
		<div ref={viewport.viewportRef}>
			<CommitGraphHeader
				isInitialLoading={false}
				templateColumns={viewport.templateColumns}
				{...viewport.headerProps}
			/>
		</div>
	);
}

function setup() {
	vi.stubGlobal(
		"ResizeObserver",
		class {
			observe: () => void;
			constructor(
				callback: (entries: { contentRect: { width: number } }[]) => void,
			) {
				this.observe = () => callback([{ contentRect: { width: 720 } }]);
			}
			disconnect() {}
		},
	);
	render(<Table />);
	const handle = screen.getByRole("button", { name: "Resize Graph column" });
	const width = () => Number.parseInt(handle.title, 10);
	expect(width()).toBe(88);
	return { handle, width };
}

describe("commit graph dividers", () => {
	afterEach(() => vi.unstubAllGlobals());

	it("resizes by keyboard within both limits and resets without moving focus", () => {
		const { handle, width } = setup();
		handle.focus();
		fireEvent.keyDown(handle, { key: "ArrowRight" });
		expect(width()).toBe(100);
		fireEvent.keyDown(handle, { key: "ArrowLeft", shiftKey: true });
		expect(width()).toBe(99);
		fireEvent.keyDown(handle, { key: "Home" });
		expect(width()).toBe(64);
		fireEvent.keyDown(handle, { key: "End" });
		expect(width()).toBe(208);
		fireEvent.keyDown(handle, { key: "Enter" });
		expect(width()).toBe(88);
		expect(handle).toHaveFocus();
	});

	it.each([
		"pointercancel",
		"blur",
	])("rolls a drag back on %s, then permits another drag", (event) => {
		const { handle, width } = setup();
		fireEvent.keyDown(handle, { key: "ArrowRight" });
		fireEvent.pointerDown(handle, { button: 0, clientX: 80 });
		fireEvent.pointerMove(window, { clientX: 105 });
		expect(width()).toBe(125);
		fireEvent(window, new Event(event));
		fireEvent.pointerMove(window, { clientX: 170 });
		expect(width()).toBe(100);
		fireEvent.pointerDown(handle, { button: 0, clientX: 100 });
		fireEvent.pointerMove(window, { clientX: 110 });
		fireEvent.pointerUp(window);
		fireEvent.pointerMove(window, { clientX: 120 });
		expect(width()).toBe(110);
		fireEvent.doubleClick(handle);
		expect(width()).toBe(88);
	});

	it("ignores secondary buttons", () => {
		const { handle, width } = setup();
		fireEvent.pointerDown(handle, { button: 2, clientX: 50 });
		fireEvent.pointerMove(window, { clientX: 120 });
		expect(width()).toBe(88);
	});
});
