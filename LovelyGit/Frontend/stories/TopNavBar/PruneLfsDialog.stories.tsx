import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { PruneLfsDialog } from "@/components/TopNavBar/components/PruneLfsDialog";
import { expectFocused, expectFullyVisible } from "../checks";

const meta = {
	title: "Git LFS/Prune review",
	component: PruneLfsDialog,
	args: { busy: false, failure: null, onConfirm: fn(), onCancel: fn() },
	parameters: {
		docs: {
			description: {
				component:
					"Reviews local cache pruning before onConfirm runs. Cancel receives focus first. Escape calls onCancel while idle. busy prevents repeat submission or dismissal. A failure remains visible so the user can cancel or retry.",
			},
		},
	},
} satisfies Meta<typeof PruneLfsDialog>;
export default meta;
type Story = StoryObj<typeof meta>;
export const Retry: Story = {
	globals: { theme: "Midnight" },
	args: { failure: "The local LFS cache is locked." },
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("alertdialog"));
		await expectFocused(body.getByRole("button", { name: "Cancel" }));
		await expect(body.getByRole("alert")).toHaveTextContent("locked");
		await userEvent.keyboard("{Escape}");
		await expect(args.onCancel).toHaveBeenCalledOnce();
		await expect(args.onConfirm).not.toHaveBeenCalled();
	},
};
export const Pruning: Story = {
	args: { busy: true },
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("alertdialog"));
		await expect(body.getByRole("status")).toHaveTextContent("Pruning");
		await expect(body.getByRole("button", { name: "Cancel" })).toBeDisabled();
		await expect(
			body.getByRole("button", { name: "Prune cache" }),
		).toBeDisabled();
		await userEvent.keyboard("{Escape}");
		await expect(args.onCancel).not.toHaveBeenCalled();
	},
};
