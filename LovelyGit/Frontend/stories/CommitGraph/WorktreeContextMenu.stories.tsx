import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { WorktreeContextMenu } from "@/components/CommitGraph/components/WorktreeContextMenu";
import { expectFullyVisible } from "../checks";
import { worktree } from "../fixtures/worktree";

const meta = {
	title: "Worktrees/WorktreeContextMenu",
	component: WorktreeContextMenu,
	args: {
		worktree,
		disabled: false,
		onAction: fn(),
		children: <button type="button">Review worktree</button>,
	},
	parameters: {
		docs: {
			description: {
				component:
					"Right-click a checkout to open its actions. The current checkout and locked worktrees cannot be removed. Use the arrow keys to navigate and Escape to dismiss. Remove opens a separate review.",
			},
		},
	},
} satisfies Meta<typeof WorktreeContextMenu>;
export default meta;
type Story = StoryObj<typeof meta>;
export const Locked: Story = {
	args: {
		worktree: { ...worktree, isLocked: true, lockReason: "Offline drive" },
	},
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await userEvent.pointer({
			target: canvas.getByRole("button"),
			keys: "[MouseRight]",
		});
		const menu = await body.findByRole("menu", { name: /review worktree/ });
		await expectFullyVisible(menu);
		const remove = within(menu).getByRole("menuitem", {
			name: /Remove worktree/,
		});
		await expect(remove).toHaveAttribute("aria-disabled", "true");
		await expect(
			within(menu).getByRole("menuitem", { name: "Unlock worktree" }),
		).not.toHaveAttribute("aria-disabled", "true");
		await expect(args.onAction).not.toHaveBeenCalled();
	},
};
export const RequestReview: Story = {
	globals: { theme: "Midnight" },
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		const row = canvas.getByRole("button");
		await userEvent.pointer({ target: row, keys: "[MouseRight]" });
		await expectFullyVisible(await body.findByRole("menu"));
		await userEvent.keyboard("{Escape}");
		await expect(args.onAction).not.toHaveBeenCalled();
		await userEvent.pointer({ target: row, keys: "[MouseRight]" });
		await userEvent.click(
			await body.findByRole("menuitem", { name: /Remove worktree/ }),
		);
		await expect(args.onAction).toHaveBeenCalledWith("Remove", args.worktree);
	},
};
