// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { WorkingChangesPager } from "./WorkingChangesPager";

describe("WorkingChangesPager", () => {
	it("moves through bounded pages and exposes the visible range", () => {
		const onPageChange = vi.fn();
		render(
			<WorkingChangesPager
				isBusy={false}
				label="Unstaged files pages"
				onPageChange={onPageChange}
				offset={250}
				pageLength={250}
				totalCount={800}
			/>,
		);

		expect(
			screen.getByRole("navigation", { name: "Unstaged files pages" }),
		).toBeInTheDocument();
		expect(screen.getByRole("status")).toHaveTextContent("251–500 of 800");
		expect(screen.getByRole("status")).toHaveAttribute("aria-live", "polite");
		fireEvent.click(screen.getByRole("button", { name: "Previous file page" }));
		fireEvent.click(screen.getByRole("button", { name: "Next file page" }));
		fireEvent.click(screen.getByRole("button", { name: "First file page" }));
		fireEvent.click(screen.getByRole("button", { name: "Last file page" }));
		expect(onPageChange).toHaveBeenNthCalledWith(1, 0);
		expect(onPageChange).toHaveBeenNthCalledWith(2, 500);
		expect(onPageChange).toHaveBeenNthCalledWith(3, 0);
		expect(onPageChange).toHaveBeenNthCalledWith(4, 750);
	});

	it("keeps navigation focus while a page is loading", () => {
		const onPageChange = vi.fn();
		const { rerender } = render(
			<WorkingChangesPager
				isBusy={false}
				label="Unstaged files pages"
				onPageChange={onPageChange}
				offset={0}
				pageLength={250}
				totalCount={800}
			/>,
		);

		const nextButton = screen.getByRole("button", { name: "Next file page" });
		nextButton.focus();
		fireEvent.click(nextButton);
		expect(onPageChange).toHaveBeenCalledWith(250);
		rerender(
			<WorkingChangesPager
				isBusy
				label="Unstaged files pages"
				onPageChange={onPageChange}
				offset={0}
				pageLength={250}
				totalCount={800}
			/>,
		);

		expect(nextButton).toHaveFocus();
		expect(nextButton).not.toBeDisabled();
		expect(nextButton).toHaveAttribute("aria-disabled", "true");
		expect(
			screen.getByRole("navigation", { name: "Unstaged files pages" }),
		).toHaveAttribute("aria-busy", "true");
		fireEvent.click(nextButton);
		expect(onPageChange).toHaveBeenCalledTimes(1);
	});
});
