import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, waitFor, within } from "storybook/test";
import { LfsManager } from "@/components/TopNavBar/components/LfsManager";
import { showLfs } from "../../.storybook/lfsFixture";
import {
	expectFocused,
	expectFullyVisible,
	expectOverlayCleanup,
	expectZoomedDialogFits,
} from "../checks";

const meta = {
	title: "Git LFS/Manager",
	component: LfsManager,
	args: { repositoryId: "lfs-demo" },
	parameters: {
		docs: {
			description: {
				component:
					"Opens Git LFS for the current saved repository. A null repositoryId disables the toolbar button. Press Enter to open it. Pruning requires a second decision. Escape cancels the review or closes the panel and restores focus. Changing tabs discards the previous review. The isolated repository here only changes in memory.",
			},
		},
	},
} satisfies Meta<typeof LfsManager>;
export default meta;
type Story = StoryObj<typeof meta>;

export const ReviewAndRetry: Story = {
	beforeEach: () =>
		showLfs("lfs-demo", { patterns: ["*.psd"], reject: "Prune" }),
	play: async ({ canvas, canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		const trigger = canvas.getByRole("button", { name: "Manage Git LFS" });
		trigger.focus();
		await userEvent.keyboard("{Enter}");
		const dialog = await body.findByRole("dialog", { name: "Git LFS" });
		await expectFullyVisible(dialog);
		const prune = await body.findByRole("button", { name: "Prune cache" });
		await expectZoomedDialogFits(dialog);
		await userEvent.click(prune);
		const firstReview = await body.findByRole("alertdialog");
		await expectFullyVisible(firstReview);
		const first = within(firstReview);
		await expectFocused(first.getByRole("button", { name: "Cancel" }));
		await userEvent.keyboard("{Escape}");
		await expectFocused(prune);
		await userEvent.keyboard("{Enter}");
		const review = await body.findByRole("alertdialog");
		await expectFullyVisible(review);
		await expectZoomedDialogFits(review);
		const prompt = within(review);
		await expectFocused(prompt.getByRole("button", { name: "Cancel" }));
		await userEvent.tab();
		await expectFocused(prompt.getByRole("button", { name: "Prune cache" }));
		await userEvent.keyboard("{Enter}");
		await expect(await prompt.findByRole("alert")).toHaveTextContent("locked");
		await expectFocused(prompt.getByRole("button", { name: "Cancel" }));
		await userEvent.click(prompt.getByRole("button", { name: "Prune cache" }));
		await waitFor(() => expect(body.queryByRole("alertdialog")).toBeNull());
		await expectFocused(prune);
		await userEvent.keyboard("{Escape}");
		await expectFocused(trigger);
		await expectOverlayCleanup(canvasElement);
	},
};

export const NoCheckout: Story = {
	args: { repositoryId: null },
	play: async ({ canvas }) => {
		await expect(
			canvas.getByRole("button", { name: "Manage Git LFS" }),
		).toBeDisabled();
	},
};
