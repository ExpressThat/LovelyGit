// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import { expect, it, vi } from "vitest";
import { WorkingChangesListSplitter } from "./WorkingChangesListLayout";

it("exposes the current staged and unstaged split", () => {
	render(
		<WorkingChangesListSplitter
			onPointerDown={vi.fn()}
			onResizeBy={vi.fn()}
			value={1}
		/>,
	);

	const splitter = screen.getByRole("separator", {
		name: "Resize staged and unstaged lists",
	});
	expect(splitter).toHaveAttribute("aria-orientation", "horizontal");
	expect(splitter).toHaveAttribute("aria-valuemin", "13");
	expect(splitter).toHaveAttribute("aria-valuemax", "88");
	expect(splitter).toHaveAttribute("aria-valuenow", "50");
	expect(splitter).toHaveAttribute(
		"aria-valuetext",
		"50% unstaged, 50% staged",
	);
});

it.each([
	["ArrowUp", -0.1],
	["ArrowDown", 0.1],
] as const)("handles %s without scrolling the panel", (key, delta) => {
	const onResizeBy = vi.fn();
	render(
		<WorkingChangesListSplitter
			onPointerDown={vi.fn()}
			onResizeBy={onResizeBy}
			value={1}
		/>,
	);

	const splitter = screen.getByRole("separator");
	expect(fireEvent.keyDown(splitter, { key })).toBe(false);
	expect(onResizeBy).toHaveBeenCalledWith(delta);
});

it("leaves unrelated keys to their native behavior", () => {
	const onResizeBy = vi.fn();
	render(
		<WorkingChangesListSplitter
			onPointerDown={vi.fn()}
			onResizeBy={onResizeBy}
			value={1}
		/>,
	);

	expect(
		fireEvent.keyDown(screen.getByRole("separator"), { key: "Enter" }),
	).toBe(true);
	expect(onResizeBy).not.toHaveBeenCalled();
});
