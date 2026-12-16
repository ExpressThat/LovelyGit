import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { DeinitializeSubmoduleDialog } from "@/components/TopNavBar/components/DeinitializeSubmoduleDialog";
import { moduleRow } from "../../.storybook/submoduleFixture";
import {
	expectFits,
	expectFocused,
	expectFullyVisible,
	expectZoomedDialogFits,
} from "../checks";

const meta = {
	title: "Submodules/Deinitialize",
	component: DeinitializeSubmoduleDialog,
	args: {
		submodule: moduleRow,
		busy: false,
		error: null,
		onConfirm: fn(),
		onCancel: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Review the local folder and full commit ID before removing files. Cancel receives focus first. Tab to Deinitialize and press Enter to proceed. Escape cancels until the command starts. The action requires a verified checkout. Failures remain in the alert dialog for review.",
			},
		},
	},
} satisfies Meta<typeof DeinitializeSubmoduleDialog>;
export default meta;
type Story = StoryObj<typeof meta>;
export const Blocked: Story = {
	globals: { theme: "Midnight" },
	args: {
		error: "Move local changes outside the submodule before trying again.",
		submodule: {
			...moduleRow,
			path: `packages/clients/desktop/${"long-folder-".repeat(4)}map-kit`,
		},
	},
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		const dialog = await body.findByRole("alertdialog");
		await expectFullyVisible(dialog);
		await expectFocused(body.getByRole("button", { name: "Cancel" }));
		await expect(body.getByRole("alert")).toHaveTextContent(
			"Move local changes",
		);
		await expectFits(dialog);
		await expectZoomedDialogFits(dialog);
		await userEvent.keyboard("{Escape}");
		await expect(args.onCancel).toHaveBeenCalledOnce();
		await expect(args.onConfirm).not.toHaveBeenCalled();
	},
};
export const Removing: Story = {
	args: { busy: true },
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("alertdialog"));
		await expect(body.getByRole("status")).toHaveTextContent(
			"Checking local files",
		);
		for (const button of body.getAllByRole("button"))
			await expect(button).toBeDisabled();
		await userEvent.keyboard("{Escape}");
		await expect(args.onCancel).not.toHaveBeenCalled();
	},
};
