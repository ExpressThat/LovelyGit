// @vitest-environment jsdom
import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { SubmoduleRow } from "./SubmoduleRow";

describe("SubmoduleRow", () => {
	it("names and invokes the destructive action for its submodule", () => {
		const onDeinitialize = vi.fn();
		render(
			<SubmoduleRow
				busy={false}
				disabled={false}
				onDeinitialize={onDeinitialize}
				onRun={vi.fn()}
				submodule={{
					reviewId: "review",
					branch: "main",
					currentCommit: "1".repeat(40),
					expectedCommit: "1".repeat(40),
					name: "library",
					path: "deps/library",
					state: "Current",
					url: "../library.git",
				}}
			/>,
		);

		fireEvent.click(
			screen.getByRole("button", { name: "Deinitialize library" }),
		);

		expect(onDeinitialize).toHaveBeenCalledOnce();
	});
});

it.each([
	"Current",
	"DifferentCommit",
	"MissingFromHead",
] as const)("never offers removal for an unverified %s row and hides URL credentials", (state) => {
	const onDeinitialize = vi.fn();
	render(
		<SubmoduleRow
			busy={false}
			disabled={false}
			onDeinitialize={onDeinitialize}
			onRun={vi.fn()}
			submodule={{
				reviewId: null,
				name: "kit",
				path: "deps/kit",
				expectedCommit: "1".repeat(40),
				currentCommit: "2".repeat(40),
				branch: null,
				state,
				url: "https://reader:private@example.invalid/kit?token=hidden#detail",
			}}
		/>,
	);
	const target = screen.getByRole("button", { name: "Deinitialize kit" });
	expect(target).toBeDisabled();
	fireEvent.click(target);
	expect(onDeinitialize).not.toHaveBeenCalled();
	expect(screen.getByText("https://example.invalid/kit")).toHaveAttribute(
		"title",
		"https://example.invalid/kit",
	);
	expect(screen.getByRole("article").outerHTML).not.toMatch(
		/reader:private|hidden#detail/,
	);
});
