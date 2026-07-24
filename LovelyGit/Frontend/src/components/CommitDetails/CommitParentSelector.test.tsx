// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import {
	CommitParentSelector,
	parentNavigationIndex,
} from "./CommitParentSelector";

const parents = ["a".repeat(40), "b".repeat(40)];

describe("CommitParentSelector", () => {
	it("describes and selects either merge parent", async () => {
		const onChange = vi.fn();
		const user = userEvent.setup();
		render(
			<CommitParentSelector
				busy={false}
				onChange={onChange}
				parents={parents}
				selectedIndex={0}
			/>,
		);

		expect(
			screen.getByRole("button", {
				name: "Compare against parent 1, aaaaaaa",
			}),
		).toHaveAttribute("aria-pressed", "true");
		await user.click(
			screen.getByRole("button", {
				name: "Compare against parent 2, bbbbbbb",
			}),
		);
		expect(onChange).toHaveBeenCalledWith(1);
	});

	it("stays absent for ordinary commits and locks during refresh", () => {
		const { rerender } = render(
			<CommitParentSelector
				busy={false}
				onChange={vi.fn()}
				parents={[parents[0]]}
				selectedIndex={0}
			/>,
		);
		expect(
			screen.queryByRole("group", { name: "Merge commit parent" }),
		).not.toBeInTheDocument();

		rerender(
			<CommitParentSelector
				busy
				onChange={vi.fn()}
				parents={parents}
				selectedIndex={1}
			/>,
		);
		for (const button of screen.getAllByRole("button")) {
			expect(button).toBeDisabled();
		}
	});

	it("keeps large parent sets readable and supports roving arrow navigation", async () => {
		const onChange = vi.fn();
		const user = userEvent.setup();
		const manyParents = Array.from({ length: 12 }, (_, index) =>
			index.toString(16).repeat(40),
		);
		render(
			<CommitParentSelector
				busy={false}
				onChange={onChange}
				parents={manyParents}
				selectedIndex={0}
			/>,
		);

		const group = screen.getByRole("group", { name: "Merge commit parent" });
		expect(group).toHaveAttribute("role", "group");
		expect(group).toHaveClass("custom-scrollbar", "overflow-x-auto");
		const first = screen.getByRole("button", {
			name: "Compare against parent 1, 0000000",
		});
		const second = screen.getByRole("button", {
			name: "Compare against parent 2, 1111111",
		});
		expect(first).toHaveClass("w-32", "shrink-0");
		expect(first).toHaveAttribute("tabindex", "0");
		expect(second).toHaveAttribute("tabindex", "-1");

		first.focus();
		await user.keyboard("{ArrowRight}");
		expect(second).toHaveFocus();
		expect(onChange).toHaveBeenCalledWith(1);
	});

	it("wraps directional navigation and supports range shortcuts", () => {
		expect(parentNavigationIndex("ArrowLeft", 0, 12)).toBe(11);
		expect(parentNavigationIndex("ArrowDown", 11, 12)).toBe(0);
		expect(parentNavigationIndex("Home", 8, 12)).toBe(0);
		expect(parentNavigationIndex("End", 2, 12)).toBe(11);
		expect(parentNavigationIndex("Enter", 2, 12)).toBeNull();
		expect(parentNavigationIndex("ArrowRight", 0, 1)).toBeNull();
	});
});
