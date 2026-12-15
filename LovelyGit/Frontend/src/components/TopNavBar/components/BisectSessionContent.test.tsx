// @vitest-environment jsdom
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { BisectSessionContent } from "./BisectSessionContent";

describe("BisectSessionContent", () => {
	it("shows the actual no-checkout candidate and never tells the user to test the working tree", async () => {
		render(
			<BisectSessionContent
				state={state({ isNoCheckout: true })}
				onRun={vi.fn()}
				busyAction={null}
				isLoading={false}
			/>,
		);
		await waitFor(() => expect(screen.getByText("No checkout")).toBeVisible());
		expect(screen.getByText("c".repeat(40))).toBeVisible();
		expect(screen.getByText(/working tree is unchanged/i)).toBeVisible();
	});

	it("keeps reset available when a candidate disappears and allows rechecking", async () => {
		const user = userEvent.setup();
		const reload = vi.fn();
		const run = vi.fn();
		render(
			<BisectSessionContent
				state={state({ revisionError: "Commit is missing." })}
				onRun={run}
				onReload={reload}
				busyAction={null}
				isLoading={false}
			/>,
		);
		expect(screen.getByRole("alert")).toHaveTextContent("Commit is missing.");
		expect(screen.queryByRole("button", { name: /Mark current/ })).toBeNull();
		await user.click(
			screen.getByRole("button", { name: "Reload bisect session" }),
		);
		expect(reload).toHaveBeenCalledOnce();
		await user.click(
			screen.getByRole("button", { name: "Reset bisect session" }),
		);
		expect(run).toHaveBeenCalledWith("Reset");
	});

	it("does not enable actions against a cached session while verifying it", () => {
		render(
			<BisectSessionContent
				state={state()}
				onRun={vi.fn()}
				busyAction={null}
				isLoading
			/>,
		);
		expect(screen.getByRole("status")).toHaveTextContent(
			"Reading bisect state",
		);
		expect(screen.queryByRole("button")).toBeNull();
	});
	it("marks the current revision bad and presents a discovered culprit", async () => {
		const user = userEvent.setup();
		const onRun = vi.fn();
		const view = render(
			<BisectSessionContent
				busyAction={null}
				isLoading={false}
				onRun={onRun}
				state={state()}
			/>,
		);

		await user.click(
			screen.getByRole("button", { name: "Mark current revision bad" }),
		);
		expect(onRun).toHaveBeenCalledWith("MarkBad");

		view.rerender(
			<BisectSessionContent
				busyAction={null}
				isLoading={false}
				onRun={onRun}
				state={state({ firstBadCommit: "d".repeat(40) })}
			/>,
		);
		await waitFor(() =>
			expect(screen.getByText("First bad commit found")).toBeVisible(),
		);
		expect(
			screen.getByRole("button", { name: "Reset bisect session" }),
		).toBeVisible();
	});
});

function state(overrides = {}) {
	return {
		badCommit: "b".repeat(40),
		currentCommit: "c".repeat(40),
		currentSubject: "Midpoint",
		firstBadCommit: null,
		isNoCheckout: false,
		revisionError: null,
		stateId: "candidate-a",
		goodCommits: ["a".repeat(40)],
		isActive: true,
		startingReference: "main",
		...overrides,
	};
}
