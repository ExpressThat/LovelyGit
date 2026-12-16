// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { useState } from "react";
import { describe, expect, it, vi } from "vitest";
import { CommitStagedForm } from "./CommitStagedForm";

vi.mock("./CommitIdentityControl", () => ({
	CommitIdentityControl: () => <div>Commit identity</div>,
}));

describe("CommitStagedForm", () => {
	it("keeps the composer compact until the user expands it", async () => {
		const user = userEvent.setup();
		const onExpandedChange = vi.fn();
		renderForm({ isExpanded: false, onExpandedChange, stagedCount: 12 });

		expect(
			screen.getByRole("region", { name: "Commit staged changes" }),
		).toBeVisible();
		expect(screen.getByText("12 staged")).toBeVisible();
		expect(screen.queryByLabelText("Commit title")).toBeNull();
		await user.click(
			screen.getByRole("button", { name: /Commit staged changes/ }),
		);
		expect(onExpandedChange).toHaveBeenCalledWith(true);
	});

	it("shows a draft marker for a body-only draft without exposing its text when collapsed", () => {
		renderForm({
			isExpanded: false,
			commitTitle: "",
			commitBody: "Private note",
		});
		expect(
			screen.getByRole("button", { name: /Commit staged changes.*Draft/ }),
		).toBeVisible();
		expect(screen.queryByText("Private note")).toBeNull();
	});
	it("shows no draft marker for a blank message", () => {
		renderForm({ isExpanded: false, commitTitle: "", commitBody: "" });
		expect(screen.queryByText("Draft")).toBeNull();
	});
	it("moves focus into the title and back to the toggle on keyboard collapse", async () => {
		const user = userEvent.setup();
		function Composer() {
			const [expanded, setExpanded] = useState(false);
			return (
				<CommitStagedForm
					{...formProps()}
					isExpanded={expanded}
					onExpandedChange={setExpanded}
				/>
			);
		}
		render(<Composer />);
		await user.tab();
		await user.keyboard("{Enter}");
		expect(screen.getByRole("textbox", { name: "Commit title" })).toHaveFocus();
		await user.tab({ shift: true });
		await user.keyboard("{Enter}");
		expect(
			screen.getByRole("button", { name: /Commit staged changes/ }),
		).toHaveFocus();
	});
	it("exposes the expanded composer and every editable field by name", () => {
		renderForm();

		expect(
			screen.getByRole("region", { name: "Commit staged changes" }),
		).toBeVisible();
		expect(
			screen.getByRole("heading", { name: "Commit staged changes" }),
		).toBeVisible();
		expect(
			screen.getByRole("textbox", { name: "Commit title" }),
		).toHaveAccessibleDescription("67 recommended title characters remaining.");
		expect(screen.getByRole("textbox", { name: "Commit body" })).toBeVisible();
		expect(
			screen.getByRole("switch", { name: "Amend last commit" }),
		).toHaveAccessibleDescription(
			"Rewrite HEAD with this message and any staged changes.",
		);
		expect(
			screen.getByRole("switch", { name: "Sign this commit" }),
		).toHaveAccessibleDescription(
			"Use the GPG or SSH signing key configured in Git.",
		);
	});

	it("describes titles that exceed the recommended length", () => {
		renderForm({ commitTitle: "x".repeat(75) });

		expect(
			screen.getByRole("textbox", { name: "Commit title" }),
		).toHaveAccessibleDescription(
			"3 characters over the recommended 72-character title length.",
		);
	});

	it("offers amend mode with an explicit history rewrite warning", async () => {
		const user = userEvent.setup();
		const onAmendChange = vi.fn();
		renderForm({ onAmendChange });

		await user.click(screen.getByRole("switch", { name: "Amend last commit" }));

		expect(onAmendChange.mock.calls[0]?.[0]).toBe(true);
		expect(
			screen.getByText(
				"Rewrite HEAD with this message and any staged changes.",
			),
		).toBeVisible();
	});

	it("describes the rewritten hash and changes the primary action", () => {
		renderForm({
			amendPreview: {
				hash: "a".repeat(40),
				headReference: "refs/heads/feature/harbor",
			},
		});
		const status = screen.getByRole("status", { name: "Amend preview" });
		expect(status).toHaveTextContent("feature/harbor");
		expect(status).toHaveTextContent("aaaaaaaa");

		expect(
			screen.getByText(
				"Amending replaces the current commit and changes its hash.",
			),
		).toBeVisible();
		expect(screen.getByRole("button", { name: "Amend commit" })).toBeEnabled();
	});

	it("replaces the switch with a named loader while fetching HEAD", () => {
		renderForm({ isLoadingAmendMessage: true });

		expect(screen.getByLabelText("Loading last commit")).toBeVisible();
		expect(
			screen.queryByRole("switch", { name: /^Amend last commit/ }),
		).not.toBeInTheDocument();
	});

	it("rejects blank titles and unavailable commit state", () => {
		renderForm({ commitTitle: "   " });
		expect(screen.getByRole("button", { name: "Commit" })).toBeDisabled();

		renderForm({ canCommit: false, commitTitle: "Ready" });
		expect(screen.getAllByRole("button", { name: "Commit" })[1]).toBeDisabled();
	});

	it("disables every editable control while a mutation is active", () => {
		renderForm({ isBusy: true });

		expect(screen.getByLabelText("Commit title")).toBeDisabled();
		expect(screen.getByLabelText("Commit body")).toBeDisabled();
		expect(
			screen.getByRole("switch", { name: /^Amend last commit/ }),
		).toHaveAttribute("aria-disabled", "true");
		expect(screen.getByRole("button", { name: "Commit" })).toBeDisabled();
		expect(
			screen.getByRole("button", { name: "Undo last commit" }),
		).toBeDisabled();
	});

	it("opens the undo workflow from a dedicated secondary action", async () => {
		const user = userEvent.setup();
		const onUndo = vi.fn();
		renderForm({ onUndo });

		await user.click(screen.getByRole("button", { name: "Undo last commit" }));

		expect(onUndo).toHaveBeenCalledOnce();
	});

	it("keeps focus on Undo across a second status refresh without allowing another undo", async () => {
		const user = userEvent.setup();
		const props = formProps();
		const { rerender } = render(<CommitStagedForm {...props} />);
		const undo = screen.getByRole("button", { name: "Undo last commit" });
		await user.click(undo);
		rerender(<CommitStagedForm {...props} isBusy />);
		expect(undo).toHaveAttribute("aria-disabled", "true");
		expect(undo).toHaveFocus();
		await user.keyboard("{Enter} ");
		expect(props.onUndo).toHaveBeenCalledTimes(1);
		rerender(<CommitStagedForm {...props} />);
		expect(undo).toHaveFocus();
		await user.keyboard("{Enter}");
		expect(props.onUndo).toHaveBeenCalledTimes(2);
	});

	it("allows signing to be overridden for this commit", async () => {
		const user = userEvent.setup();
		const onSigningChange = vi.fn();
		renderForm({ isSigningCommit: true, onSigningChange });
		const signing = screen.getByRole("switch", { name: /^Sign this commit/ });
		expect(signing).toBeChecked();
		await user.click(signing);
		expect(onSigningChange.mock.calls[0]?.[0]).toBe(false);
	});
});

function renderForm(
	overrides: Partial<Parameters<typeof CommitStagedForm>[0]> = {},
) {
	render(<CommitStagedForm {...formProps()} {...overrides} />);
}

function formProps() {
	return {
		canCommit: true,
		commitBody: "Body",
		commitTitle: "Title",
		amendPreview: null,
		isBusy: false,
		isCommitting: false,
		isLoadingAmendMessage: false,
		isSigningCommit: false,
		onAmendChange: vi.fn(),
		onCommit: vi.fn(),
		onCommitBodyChange: vi.fn(),
		onCommitTitleChange: vi.fn(),
		onSigningChange: vi.fn(),
		onUndo: vi.fn(),
		repositoryId: "repository-1",
	};
}
