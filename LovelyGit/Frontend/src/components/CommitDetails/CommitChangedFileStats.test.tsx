// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { CommitChangedFileStats } from "./CommitChangedFileStats";

const file = {
	additions: 8,
	deletions: 3,
	isBinary: false,
	oldPath: null,
	path: "src/large.ts",
	status: "Modified",
};

describe("CommitChangedFileStats", () => {
	it("renders exact file totals when available", () => {
		render(
			<button type="button">
				<CommitChangedFileStats file={file} visible />
			</button>,
		);

		expect(screen.getByText("+8")).toBeInTheDocument();
		expect(screen.getByText("-3")).toBeInTheDocument();
		expect(screen.getByRole("button")).toHaveAccessibleName(
			"8 additions, 3 deletions",
		);
		expect(screen.getByText("+8")).toHaveAttribute("aria-hidden", "true");
	});

	it("groups large totals for sighted and screen-reader users", () => {
		render(
			<button type="button">
				<CommitChangedFileStats
					file={{ ...file, additions: 12_345, deletions: 6_789 }}
					visible
				/>
			</button>,
		);

		expect(screen.getByText("+12,345")).toBeInTheDocument();
		expect(screen.getByText("-6,789")).toBeInTheDocument();
		expect(screen.getByRole("button")).toHaveAccessibleName(
			"12,345 additions, 6,789 deletions",
		);
	});

	it("hides zero placeholders when totals are deferred", () => {
		const { container } = render(
			<CommitChangedFileStats
				file={{ ...file, additions: 0, deletions: 0 }}
				visible={false}
			/>,
		);

		expect(container).toBeEmptyDOMElement();
	});
});
