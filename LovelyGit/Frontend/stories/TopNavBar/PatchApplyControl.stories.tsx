import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor, within } from "storybook/test";
import { PatchApplyControl } from "@/components/TopNavBar/components/PatchApplyControl";
import {
	expectFocused,
	expectFullyVisible,
	expectOverlayCleanup,
	expectZoomedDialogFits,
} from "../checks";

const meta = {
	title: "Toolbar/PatchApplyControl",
	component: PatchApplyControl,
	args: { repositoryId: "staged", onApplied: fn() },
	parameters: {
		docs: {
			description: {
				component:
					"Opens a patch for the active checkout. Choose staging and direction, then confirm the reviewed file. Changing tabs clears the review. An edited file requires a fresh choice. Escape dismisses an idle review and returns to the toolbar. These examples use an isolated file picker and Git fixture.",
			},
		},
	},
} satisfies Meta<typeof PatchApplyControl>;
export default meta;
type Story = StoryObj<typeof meta>;

export const StageInverse: Story = {
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		const trigger = canvas.getByRole("button", { name: "Apply patch" });
		await userEvent.tab();
		await expectFocused(trigger);
		await userEvent.keyboard("{Enter}");
		const body = within(canvasElement.ownerDocument.body);
		const dialog = await body.findByRole("dialog", { name: "Apply patch" });
		const preview = within(dialog);
		await expectFullyVisible(await preview.findByText("docs/shortcuts.md"));
		await expectZoomedDialogFits(dialog);
		await userEvent.click(
			preview.getByRole("checkbox", { name: "Reverse patch" }),
		);
		await userEvent.click(
			preview.getByRole("checkbox", { name: "Stage applied changes" }),
		);
		await expect(preview.getAllByText("+1")).toHaveLength(2);
		await expect(preview.getAllByText("−3")).toHaveLength(2);
		await userEvent.click(preview.getByRole("button", { name: "Apply patch" }));
		await waitFor(() => expect(args.onApplied).toHaveBeenCalledOnce());
		await expectOverlayCleanup(canvasElement);
		await expectFocused(trigger);
	},
};

export const ChangedAfterPreview: Story = {
	args: { repositoryId: "changed" },
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		const trigger = canvas.getByRole("button", { name: "Apply patch" });
		await userEvent.click(trigger);
		const body = within(canvasElement.ownerDocument.body);
		const dialog = within(await body.findByRole("dialog"));
		await expectFullyVisible(await dialog.findByText("docs/shortcuts.md"));
		await userEvent.click(dialog.getByRole("button", { name: "Apply patch" }));
		await expect(await dialog.findByRole("alert")).toHaveTextContent(
			"Choose the file again",
		);
		await expect(args.onApplied).not.toHaveBeenCalled();
		await expect(dialog.getByRole("button", { name: "Cancel" })).toBeEnabled();
		await userEvent.keyboard("{Escape}");
		await expectOverlayCleanup(canvasElement);
		await expectFocused(trigger);
	},
};

export const CancelPicker: Story = {
	args: { repositoryId: "cancel" },
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		const trigger = canvas.getByRole("button", { name: "Apply patch" });
		await userEvent.click(trigger);
		await waitFor(() => expect(trigger).toBeEnabled());
		await expectOverlayCleanup(canvasElement);
		await expect(args.onApplied).not.toHaveBeenCalled();
	},
};

export const NoCheckout: Story = {
	args: { repositoryId: null },
	play: async ({ canvas }) => {
		await expect(
			canvas.getByRole("button", { name: "Apply patch" }),
		).toBeDisabled();
	},
};
