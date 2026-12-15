// @vitest-environment jsdom
import { act, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, expect, it, vi } from "vitest";
import {
	commitDraftSubmission,
	editCommitDraft,
	forgetCommitDraft,
	getCommitDraft,
} from "@/lib/commitDrafts";
import { RemoveWorktreeDialog } from "./RemoveWorktreeDialog";

const id = "saved-checkout";
const worktree = {
	path: "Z:/Lab/Dock",
	branchName: "feature/dock",
	detachedHead: null,
	isMain: false,
	isCurrent: false,
	isLocked: false,
	lockReason: "",
};
const keep = () => screen.getByRole("button", { name: "Keep worktree" });
const force = () =>
	screen.getByRole("checkbox", { name: "Force remove worktree with changes" });
const discard = () => screen.getByRole("checkbox", { name: /Discard unsent/ });
const remove = () =>
	screen.getByRole("button", {
		name: /^(Force remove worktree|Remove worktree|Removing)/,
	});
const onClose = vi.fn();
const onConfirm = vi.fn();
const props = { isBusy: false, worktree, onClose, onConfirm, tabId: id };
afterEach(() => {
	forgetCommitDraft(id);
	vi.clearAllMocks();
});

it("cannot force removal of the primary checkout", async () => {
	render(
		<RemoveWorktreeDialog
			{...props}
			worktree={{ ...worktree, isMain: true }}
		/>,
	);
	expect(await screen.findByRole("status")).toHaveTextContent(
		"primary worktree",
	);
	expect(force()).toHaveAttribute("aria-disabled", "true");
	expect(remove()).toBeDisabled();
	await userEvent.setup().click(remove());
	expect(onConfirm).not.toHaveBeenCalled();
});

it("requires fresh discard consent independent of force and preserves the draft on cancellation", async () => {
	const user = userEvent.setup();
	editCommitDraft(id, { title: "Private title", body: "" });
	render(<RemoveWorktreeDialog {...props} />);
	await waitFor(() => expect(keep()).toHaveFocus());
	expect(screen.getByRole("alertdialog")).not.toHaveTextContent(
		"Private title",
	);
	expect(remove()).toBeDisabled();
	await user.click(force());
	expect(remove()).toBeDisabled();
	expect(discard()).not.toBeChecked();
	await user.click(discard());
	expect(remove()).toBeEnabled();
	act(() => editCommitDraft(id, { title: "Replacement", body: "" }));
	expect(discard()).not.toBeChecked();
	expect(remove()).toBeDisabled();
	await user.keyboard("{Escape}");
	expect(onClose).toHaveBeenCalledOnce();
	expect(onConfirm).not.toHaveBeenCalled();
	expect(getCommitDraft(id).normal.title).toBe("Replacement");
});

it("passes the reviewed amend draft only after consent and shows errors on retry", async () => {
	const user = userEvent.setup();
	editCommitDraft(id, { title: "Edited", body: "" }, "a".repeat(40));
	const { rerender } = render(<RemoveWorktreeDialog {...props} />);
	await user.click(discard());
	await user.click(remove());
	expect(onConfirm).toHaveBeenCalledWith(false, getCommitDraft(id));
	rerender(
		<RemoveWorktreeDialog {...props} error="Worktree contains changes" />,
	);
	expect(screen.getByRole("alert")).toHaveTextContent(
		"Worktree contains changes",
	);
	expect(getCommitDraft(id).amend?.get("HEAD")?.title).toBe("Edited");
	await user.click(force());
	await user.click(remove());
	expect(onConfirm).toHaveBeenLastCalledWith(true, getCommitDraft(id));
});

it("keeps force and removal unavailable while the linked tab is committing", async () => {
	const user = userEvent.setup();
	const commit = commitDraftSubmission(id, false);
	commit.setIsCommitting(true);
	render(<RemoveWorktreeDialog {...props} />);
	expect(screen.getByRole("status")).toHaveTextContent(/commit/i);
	expect(force()).toHaveAttribute("aria-disabled", "true");
	await user.click(force());
	expect(force()).not.toBeChecked();
	expect(remove()).toBeDisabled();
	await user.click(remove());
	expect(onConfirm).not.toHaveBeenCalled();
	act(() => commit.setIsCommitting(false));
	expect(remove()).toBeEnabled();
});

it("freezes all choices and rejects Escape during native removal", async () => {
	const user = userEvent.setup();
	render(<RemoveWorktreeDialog {...props} isBusy />);
	expect(keep()).toBeDisabled();
	expect(force()).toHaveAttribute("aria-disabled", "true");
	await user.click(force());
	expect(force()).not.toBeChecked();
	expect(remove()).toBeDisabled();
	await user.keyboard("{Escape}");
	expect(onClose).not.toHaveBeenCalled();
	expect(onConfirm).not.toHaveBeenCalled();
});
