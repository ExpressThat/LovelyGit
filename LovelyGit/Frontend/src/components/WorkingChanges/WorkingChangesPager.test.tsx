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
				onPageChange={onPageChange}
				offset={250}
				pageLength={250}
				totalCount={800}
			/>,
		);

		expect(screen.getByText("251–500 of 800")).toBeInTheDocument();
		fireEvent.click(screen.getByRole("button", { name: "Previous file page" }));
		fireEvent.click(screen.getByRole("button", { name: "Next file page" }));
		fireEvent.click(screen.getByRole("button", { name: "First file page" }));
		fireEvent.click(screen.getByRole("button", { name: "Last file page" }));
		expect(onPageChange).toHaveBeenNthCalledWith(1, 0);
		expect(onPageChange).toHaveBeenNthCalledWith(2, 500);
		expect(onPageChange).toHaveBeenNthCalledWith(3, 0);
		expect(onPageChange).toHaveBeenNthCalledWith(4, 750);
	});

	it("disables navigation while a page is loading", () => {
		render(
			<WorkingChangesPager
				isBusy
				onPageChange={vi.fn()}
				offset={0}
				pageLength={250}
				totalCount={800}
			/>,
		);

		expect(
			screen.getByRole("button", { name: "Next file page" }),
		).toBeDisabled();
		expect(
			screen.getByRole("button", { name: "Last file page" }),
		).toBeDisabled();
	});
});
