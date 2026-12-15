import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { UndoLastCommitDialog } from "@/components/WorkingChanges/UndoLastCommitDialog";
import { expectFits, expectFocused, expectFullyVisible } from "../checks";

const preview = {
	hash: "a".repeat(40),
	headReference: "refs/heads/feature/harbor",
	firstParentHash: "b".repeat(40),
	parentCount: 1,
	title: "Update harbor map",
	body: "Add the west pier.",
};

const meta = {
	title: "Working changes/UndoLastCommitDialog",
	component: UndoLastCommitDialog,
	parameters: {
		docs: {
			description: {
				component:
					"Review the branch, commit and effect of moving back one commit. The parent loads the preview and owns submission, errors and dismissal. Cancel receives focus first. Tab to Undo commit and press Enter to confirm. Escape cancels while idle. A detached HEAD or initial commit cannot be undone here.",
			},
		},
	},
	args: {
		preview,
		error: null,
		isLoading: false,
		isOpen: true,
		isUndoing: false,
		onConfirm: fn(),
		onClose: fn(),
	},
} satisfies Meta<typeof UndoLastCommitDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

async function dialog(canvas: HTMLElement) {
	const panel = await within(canvas.ownerDocument.body).findByRole(
		"alertdialog",
	);
	await expectFullyVisible(panel);
	await expectFits(panel);
	return within(panel);
}

export const Review: Story = {
	play: async ({ canvasElement, userEvent, args }) => {
		const view = await dialog(canvasElement);
		await expect(view.getByRole("status")).toHaveTextContent("feature/harbor");
		await expect(view.getByText("aaaaaaaa")).toBeVisible();
		await expectFocused(view.getByRole("button", { name: "Cancel" }));
		await userEvent.tab();
		await expectFocused(view.getByRole("button", { name: "Undo commit" }));
		await userEvent.keyboard("{Enter}");
		await expect(args.onConfirm).toHaveBeenCalledOnce();
	},
};

export const BranchChanged: Story = {
	globals: { theme: "Midnight" },
	args: {
		error: "The branch changed. Reopen Undo to review the current branch.",
	},
	play: async ({ canvasElement, userEvent, args }) => {
		const view = await dialog(canvasElement);
		await expect(view.getByRole("alert")).toHaveTextContent("branch changed");
		await userEvent.keyboard("{Escape}");
		await expect(args.onClose).toHaveBeenCalled();
		await expect(args.onConfirm).not.toHaveBeenCalled();
	},
};

export const Detached: Story = {
	args: { preview: { ...preview, headReference: "HEAD" } },
	play: async ({ canvasElement }) => {
		const view = await dialog(canvasElement);
		await expect(view.getByText("Detached HEAD")).toBeVisible();
		await expect(
			view.getByRole("button", { name: "Undo commit" }),
		).toBeDisabled();
	},
};

export const InitialCommit: Story = {
	args: { preview: { ...preview, parentCount: 0, firstParentHash: null } },
	play: async ({ canvasElement }) => {
		const view = await dialog(canvasElement);
		await expect(view.getByText(/initial commit has no parent/)).toBeVisible();
		await expect(
			view.getByRole("button", { name: "Undo commit" }),
		).toBeDisabled();
	},
};

export const MergeCommit: Story = {
	args: {
		preview: {
			...preview,
			headReference: `refs/heads/feature/${"shoreline".repeat(12)}`,
			parentCount: 2,
		},
	},
	play: async ({ canvasElement }) => {
		const view = await dialog(canvasElement);
		await expectFits(view.getByRole("status"));
		await expect(view.getByText(/merge commit.*first parent/)).toBeVisible();
		await expect(
			view.getByRole("button", { name: "Undo commit" }),
		).toBeEnabled();
	},
};

export const Loading: Story = {
	args: { preview: null, isLoading: true },
	play: async ({ canvasElement }) => {
		const view = await dialog(canvasElement);
		await expect(view.getByText(/Loading last commit/)).toBeVisible();
		await expect(
			view.getByRole("button", { name: "Undo commit" }),
		).toBeDisabled();
	},
};

export const Saving: Story = {
	args: { isUndoing: true },
	play: async ({ canvasElement }) => {
		const view = await dialog(canvasElement);
		await expect(view.getByRole("button", { name: "Cancel" })).toBeDisabled();
		await expect(
			view.getByRole("button", { name: "Undoing commit…" }),
		).toBeDisabled();
	},
};
