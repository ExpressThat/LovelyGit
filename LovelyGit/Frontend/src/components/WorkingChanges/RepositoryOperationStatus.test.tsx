// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { RepositoryOperationStatus } from "./RepositoryOperationStatus";

describe("RepositoryOperationStatus", () => {
	it("names operation actions and announces the active state", async () => {
		const user = userEvent.setup();
		const onAbort = vi.fn();
		const onContinue = vi.fn();
		render(
			<RepositoryOperationStatus
				conflictCount={0}
				error={null}
				isBusy={false}
				label="Rebase"
				onAbort={onAbort}
				onContinue={onContinue}
				operation="Rebase"
			/>,
		);

		expect(
			screen.getByRole("status", { name: "Rebase in progress" }),
		).toHaveTextContent("Continue to apply the staged resolution");
		await user.click(screen.getByRole("button", { name: "Abort rebase" }));
		await user.click(screen.getByRole("button", { name: "Continue rebase" }));
		expect(onAbort).toHaveBeenCalledOnce();
		expect(onContinue).toHaveBeenCalledOnce();
	});

	it("preserves the full conflict guidance while disabling continue", () => {
		render(
			<RepositoryOperationStatus
				conflictCount={27}
				error={null}
				isBusy={false}
				label="Merge"
				onAbort={vi.fn()}
				onContinue={vi.fn()}
				operation="Merge"
			/>,
		);

		expect(
			screen.getByText(
				"Resolve and stage 27 conflicted files before continuing.",
			),
		).toHaveAttribute(
			"title",
			"Resolve and stage 27 conflicted files before continuing.",
		);
		expect(
			screen.getByRole("button", {
				name: "Resolve and stage all conflicts before continuing",
			}),
		).toBeDisabled();
	});

	it("announces operation failures without hiding retry actions", () => {
		render(
			<RepositoryOperationStatus
				conflictCount={0}
				error="Git could not continue the cherry-pick."
				isBusy={false}
				label="Cherry-pick"
				onAbort={vi.fn()}
				onContinue={vi.fn()}
				operation="CherryPick"
			/>,
		);

		expect(screen.getByRole("alert")).toHaveTextContent(
			"Git could not continue the cherry-pick.",
		);
		expect(
			screen.getByRole("button", { name: "Continue cherry-pick" }),
		).toBeEnabled();
	});
});
