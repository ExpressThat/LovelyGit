import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { LockWorktreeDialog } from "@/components/CommitGraph/components/LockWorktreeDialog";
import {
	expectFocused,
	expectFullyVisible,
	expectZoomedDialogFits,
} from "../checks";
import { worktree } from "../fixtures/worktree";

const meta = {
	title: "Worktrees/LockWorktreeDialog",
	component: LockWorktreeDialog,
	args: { worktree, isBusy: false, onClose: fn(), onConfirm: fn() },
	parameters: {
		docs: {
			description: {
				component:
					"Protect a linked checkout from pruning while its drive is offline. The reason is optional. Enter submits it and Escape cancels before Git starts. The busy state prevents dismissal. A failed lock preserves the reason and sends focus back to it for correction.",
			},
		},
	},
} satisfies Meta<typeof LockWorktreeDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

export const PortableDrive: Story = {
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(
			await body.findByRole("dialog", { name: "Lock review" }),
		);
		const input = body.getByRole("textbox", { name: /Reason/ });
		await expectFocused(input);
		await userEvent.keyboard("Offline drive{Enter}");
		await expect(args.onConfirm).toHaveBeenCalledTimes(1);
		await expect(args.onConfirm).toHaveBeenCalledWith("Offline drive");
	},
};

export const Retry: Story = {
	globals: { theme: "Midnight" },
	args: { error: "Reconnect the saved repository before retrying." },
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		const dialog = await body.findByRole("dialog");
		await expectFullyVisible(dialog);
		await expect(body.getByRole("alert")).toHaveTextContent("Reconnect");
		await expectFocused(body.getByRole("textbox"));
		await expectZoomedDialogFits(dialog);
		await userEvent.keyboard("{Escape}");
		await expect(args.onClose).toHaveBeenCalledOnce();
		await expect(args.onConfirm).not.toHaveBeenCalled();
	},
};

export const Locking: Story = {
	args: { isBusy: true },
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("dialog"));
		await expect(body.getByRole("textbox")).toBeDisabled();
		await expect(body.getByRole("button", { name: "Locking" })).toBeDisabled();
		await userEvent.keyboard("{Escape}");
		await expect(args.onClose).not.toHaveBeenCalled();
	},
};
