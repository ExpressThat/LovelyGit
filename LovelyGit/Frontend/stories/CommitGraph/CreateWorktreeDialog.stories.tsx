import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { CreateWorktreeDialog } from "@/components/CommitGraph/components/CreateWorktreeDialog";
import {
	expectFits,
	expectFocused,
	expectFullyVisible,
	expectZoomedDialogFits,
} from "../checks";
import { worktree } from "../fixtures/worktree";

const meta = {
	title: "Worktrees/CreateWorktreeDialog",
	component: CreateWorktreeDialog,
	args: {
		branchName: "review",
		branches: ["review"],
		existingWorktree: null,
		isBusy: false,
		onBranchChange: fn(),
		onChooseDestination: fn(async (): Promise<string | null> => null),
		onClose: fn(),
		onCreate: fn(),
		onOpenExisting: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Choose a local branch or supply branchName to start with a destination. Browse opens a folder picker. A failed picker or create request keeps the path and returns focus to the input. Press Enter to retry or Escape to cancel. An existing checkout offers Open instead. While Git is busy the dialog stays open.",
			},
		},
	},
} satisfies Meta<typeof CreateWorktreeDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

export const ManualEntryAfterPickerFailure: Story = {
	args: {
		onChooseDestination: fn(async () => {
			throw new Error("The folder picker is unavailable. Enter the path here.");
		}),
	},
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		const dialog = await body.findByRole("dialog", {
			name: "Worktree for review",
		});
		await expectFullyVisible(dialog);
		const input = body.getByRole("textbox", { name: "Worktree destination" });
		await expect(
			body.getByRole("button", { name: "Create worktree" }),
		).toBeDisabled();
		await userEvent.type(input, "Z:/Review");
		await userEvent.tab();
		await expectFocused(body.getByRole("button", { name: /Browse/ }));
		await userEvent.keyboard("{Enter}");
		await expect(await body.findByRole("alert")).toHaveTextContent(
			"Enter the path",
		);
		await expectFocused(input);
		await expect(input).toHaveValue("Z:/Review");
		await expectZoomedDialogFits(dialog);
		await userEvent.keyboard("{Enter}");
		await expect(args.onCreate).toHaveBeenCalledTimes(1);
		await expect(args.onCreate).toHaveBeenCalledWith("Z:/Review");
	},
};

export const OfflineDrive: Story = {
	globals: { theme: "Midnight" },
	args: {
		error:
			"This destination belongs to a saved repository. Choose another folder.",
	},
	play: async ({ canvasElement }) => {
		const body = within(canvasElement.ownerDocument.body);
		const dialog = await body.findByRole("dialog");
		await expectFullyVisible(dialog);
		await expectFocused(body.getByRole("textbox"));
		await expectFits(body.getByRole("alert"));
		await expectZoomedDialogFits(dialog);
	},
};

export const Creating: Story = {
	args: { isBusy: true },
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("dialog"));
		await expect(body.getByRole("textbox")).toBeDisabled();
		for (const button of body.getAllByRole("button"))
			await expect(button).toBeDisabled();
		await userEvent.keyboard("{Escape}");
		await expect(args.onClose).not.toHaveBeenCalled();
	},
};

export const NoLocalBranches: Story = {
	args: { branchName: "", branches: [] },
	play: async ({ canvasElement }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("dialog"));
		await expect(body.getByText(/Create a local branch/)).toBeVisible();
		await expect(body.queryByRole("textbox")).toBeNull();
	},
};

export const AlreadyCheckedOut: Story = {
	args: { existingWorktree: worktree },
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("dialog"));
		await expectFullyVisible(body.getByText(worktree.path));
		await userEvent.click(body.getByRole("button", { name: "Open worktree" }));
		await expect(args.onOpenExisting).toHaveBeenCalledWith(worktree);
		await expect(args.onCreate).not.toHaveBeenCalled();
	},
};
