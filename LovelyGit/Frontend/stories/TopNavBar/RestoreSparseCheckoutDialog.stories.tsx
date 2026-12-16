import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { RestoreSparseCheckoutDialog } from "@/components/TopNavBar/components/RestoreSparseCheckoutDialog";
import { expectFocused, expectFullyVisible } from "../checks";

const meta = {
	title: "Sparse checkout/Restore review",
	component: RestoreSparseCheckoutDialog,
	args: { busy: false, failure: null, onConfirm: fn(), onCancel: fn() },
	parameters: {
		docs: {
			description: {
				component:
					"Reviews the disk space implications of restoring all tracked files before calling onConfirm. Keep sparse checkout receives focus first. Escape calls onCancel while idle. busy prevents repeat submission or dismissal. A failure remains visible so the user can cancel or retry.",
			},
		},
	},
} satisfies Meta<typeof RestoreSparseCheckoutDialog>;
export default meta;
type Story = StoryObj<typeof meta>;
export const Retry: Story = {
	globals: { theme: "Midnight" },
	args: { failure: "The index is locked." },
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("alertdialog"));
		await expectFocused(
			body.getByRole("button", { name: "Keep sparse checkout" }),
		);
		await expect(body.getByRole("alert")).toHaveTextContent("locked");
		await userEvent.keyboard("{Escape}");
		await expect(args.onCancel).toHaveBeenCalledOnce();
		await expect(args.onConfirm).not.toHaveBeenCalled();
	},
};
export const Restoring: Story = {
	args: { busy: true },
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("alertdialog"));
		await expect(body.getByRole("status")).toHaveTextContent("Restoring");
		await expect(
			body.getByRole("button", { name: "Keep sparse checkout" }),
		).toBeDisabled();
		await expect(
			body.getByRole("button", { name: "Restore all files" }),
		).toBeDisabled();
		await userEvent.keyboard("{Escape}");
		await expect(args.onCancel).not.toHaveBeenCalled();
	},
};
