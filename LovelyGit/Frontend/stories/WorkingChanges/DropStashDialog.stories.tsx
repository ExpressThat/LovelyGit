import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { DropStashDialog } from "@/components/WorkingChanges/DropStashDialog";
import { savedWork } from "../../.storybook/stashFixture";
import { expectFits, expectFocused, expectFullyVisible } from "../checks";

const meta = {
	title: "Working changes/DropStashDialog",
	component: DropStashDialog,
	args: {
		target: savedWork,
		busyAction: null,
		onConfirm: fn(),
		onTargetChange: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Review the message and full commit ID before permanently removing an entry from the stash reflog. Cancel has initial focus. The confirmation stays open while Git runs or if Git rejects the deletion.",
			},
		},
	},
} satisfies Meta<typeof DropStashDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Cancel: Story = {
	play: async ({ args, canvasElement, userEvent }) => {
		const dialog = await within(canvasElement.ownerDocument.body).findByRole(
			"alertdialog",
		);
		await expectFullyVisible(dialog);
		await expectFocused(within(dialog).getByRole("button", { name: "Cancel" }));
		await expect(within(dialog).getByText(savedWork.commitHash)).toBeVisible();
		await userEvent.keyboard("{Escape}");
		await expect(args.onTargetChange).toHaveBeenCalledWith(null);
		await expect(args.onConfirm).not.toHaveBeenCalled();
	},
};
export const Pending: Story = {
	args: {
		busyAction: "Drop",
		target: {
			...savedWork,
			commitHash: "a".repeat(64),
			message: "checkpoint".repeat(20),
		},
	},
	play: async ({ args, canvasElement, userEvent }) => {
		const dialog = await within(canvasElement.ownerDocument.body).findByRole(
			"alertdialog",
		);
		await expectFullyVisible(dialog);
		await expectFits(dialog);
		for (const button of within(dialog).getAllByRole("button"))
			await expect(button).toBeDisabled();
		await userEvent.keyboard("{Escape}");
		await expect(args.onTargetChange).not.toHaveBeenCalled();
	},
};
