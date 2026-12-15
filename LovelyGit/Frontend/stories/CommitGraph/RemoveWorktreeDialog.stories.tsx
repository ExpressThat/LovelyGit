import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { RemoveWorktreeDialog } from "@/components/CommitGraph/components/RemoveWorktreeDialog";
import {
	commitDraftSubmission,
	forgetCommitDraft,
	getCommitDraft,
} from "@/lib/commitDrafts";
import { sampleRepository } from "../../.storybook/fixtureBridge";
import { expectFits, expectFocused, expectFullyVisible } from "../checks";
import { unsentDraft } from "../fixtures/unsentDraft";
import { primaryWorktree, worktree } from "../fixtures/worktree";

const meta = {
	title: "Worktrees/RemoveWorktreeDialog",
	component: RemoveWorktreeDialog,
	args: {
		worktree,
		tabId: sampleRepository.id,
		onClose: fn(),
		onConfirm: fn(),
		isBusy: false,
	},
	parameters: {
		docs: {
			description: {
				component:
					"Review the checkout path and branch before deleting a linked worktree. Keep worktree receives focus and Escape cancels. Force permits file deletion. Discarding any unsent message requires its own checkbox. The parent receives only the exact draft reviewed by the user. An active commit blocks removal.",
			},
		},
	},
} satisfies Meta<typeof RemoveWorktreeDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

export const ProtectedPrimary: Story = {
	args: { worktree: primaryWorktree },
	parameters: {
		docs: {
			description: {
				story:
					"A stale request to remove the primary checkout cannot be confirmed. Escape keeps the checkout.",
			},
		},
	},
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("alertdialog"));
		await expect(body.getByRole("status")).toHaveTextContent(
			"primary worktree",
		);
		await expect(
			body.getByRole("button", { name: "Remove worktree" }),
		).toBeDisabled();
		await expectFocused(body.getByRole("button", { name: "Keep worktree" }));
		await userEvent.keyboard("{Escape}");
		await expect(args.onClose).toHaveBeenCalledOnce();
		await expect(args.onConfirm).not.toHaveBeenCalled();
	},
};

export const ReviewTwoRisks: Story = {
	beforeEach: () => unsentDraft(),
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		const dialog = await body.findByRole("alertdialog", {
			name: "Remove review worktree?",
		});
		await expectFullyVisible(dialog);
		await expectFits(dialog);
		await expectFocused(body.getByRole("button", { name: "Keep worktree" }));
		await expect(
			body.getByRole("button", { name: "Remove worktree" }),
		).toBeDisabled();
		await userEvent.click(body.getByRole("checkbox", { name: /Force remove/ }));
		const remove = body.getByRole("button", { name: "Force remove worktree" });
		await expect(remove).toBeDisabled();
		await expectFullyVisible(body.getByText(/permanently deleted/));
		const consent = body.getByRole("checkbox", { name: /Discard unsent/ });
		consent.focus();
		await userEvent.keyboard(" ");
		await expect(consent).toBeChecked();
		await expect(remove).toBeEnabled();
		await userEvent.keyboard("{Escape}");
		await expect(args.onClose).toHaveBeenCalledOnce();
		await expect(args.onConfirm).not.toHaveBeenCalled();
		await expect(getCommitDraft(sampleRepository.id).normal.title).toBe(
			"Check tide marks",
		);
	},
};

export const Committing: Story = {
	globals: { theme: "Midnight" },
	beforeEach: () => {
		commitDraftSubmission(sampleRepository.id, false).setIsCommitting(true);
		return () => forgetCommitDraft(sampleRepository.id);
	},
	play: async ({ canvasElement }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("alertdialog"));
		await expect(body.getByRole("status")).toHaveTextContent(
			"A commit is running",
		);
		await expect(
			body.getByRole("button", { name: "Remove worktree" }),
		).toBeDisabled();
		await expect(body.getByRole("checkbox")).toHaveAttribute(
			"aria-disabled",
			"true",
		);
	},
};

export const DetachedHead: Story = {
	args: {
		tabId: null,
		worktree: { ...worktree, branchName: null, detachedHead: "a".repeat(64) },
	},
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		const dialog = await body.findByRole("alertdialog");
		await expectFullyVisible(dialog);
		await expectFits(dialog);
		await expect(dialog).toHaveAccessibleDescription(/Create a branch first/);
		await expect(dialog).toHaveTextContent("a".repeat(64));
		await userEvent.click(
			body.getByRole("button", { name: "Remove worktree" }),
		);
		await expect(args.onConfirm).toHaveBeenCalledWith(false);
	},
};

export const Removing: Story = {
	args: { isBusy: true },
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("alertdialog"));
		await expect(body.getByRole("button", { name: "Removing" })).toBeDisabled();
		await expect(
			body.getByRole("button", { name: "Keep worktree" }),
		).toBeDisabled();
		await userEvent.keyboard("{Escape}");
		await expect(args.onClose).not.toHaveBeenCalled();
	},
};
