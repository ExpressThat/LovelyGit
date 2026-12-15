import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { StashInspectionDialog } from "@/components/WorkingChanges/StashInspectionDialog";
import { savedWork } from "../../.storybook/stashFixture";
import { expectFullyVisible, expectZoomedDialogFits } from "../checks";

const meta = {
	title: "Working changes/StashInspectionDialog",
	component: StashInspectionDialog,
	args: { stash: savedWork, repositoryId: "inspect-stash", onClose: fn() },
	parameters: {
		docs: {
			description: {
				component:
					"Inspect tracked and untracked changes by commit ID. Choose a file to read its diff without applying the stash. Escape returns focus to the original Inspect button in the manager.",
			},
		},
	},
} satisfies Meta<typeof StashInspectionDialog>;
export default meta;
type Story = StoryObj<typeof meta>;
export const ReadOnly: Story = {
	play: async ({ canvasElement, args, userEvent }) => {
		const dialog = await within(canvasElement.ownerDocument.body).findByRole(
			"dialog",
		);
		await expectFullyVisible(dialog);
		await expectZoomedDialogFits(dialog);
		await expect(await within(dialog).findByText("2 files")).toBeVisible();
		await expect(within(dialog).queryByText("Includes untracked")).toBeNull();
		await expect(
			within(dialog).getByRole("region", { name: "Stashed files" }),
		).toBeVisible();
		await expect(
			within(dialog).queryByRole("button", { name: /Apply|Delete/ }),
		).toBeNull();
		await userEvent.keyboard("{Escape}");
		await expect(args.onClose).toHaveBeenCalledOnce();
	},
};
export const IncludesUntracked: Story = {
	args: { repositoryId: "inspect-untracked" },
	play: async ({ canvasElement }) => {
		const dialog = await within(canvasElement.ownerDocument.body).findByRole(
			"dialog",
		);
		await expectFullyVisible(dialog);
		await expect(
			await within(dialog).findByText("Includes untracked"),
		).toBeVisible();
		await expect(within(dialog).getByText("untracked.md")).toBeVisible();
		await expect(within(dialog).getByText("3 files")).toBeVisible();
	},
};
