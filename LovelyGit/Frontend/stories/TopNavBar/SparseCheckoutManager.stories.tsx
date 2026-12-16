import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, waitFor, within } from "storybook/test";
import { SparseCheckoutManager } from "@/components/TopNavBar/components/SparseCheckoutManager";
import { showSparse } from "../../.storybook/sparseFixture";
import {
	expectFocused,
	expectFullyVisible,
	expectOverlayCleanup,
	expectZoomedDialogFits,
} from "../checks";

const meta = {
	title: "Sparse checkout/Manager",
	component: SparseCheckoutManager,
	args: { repositoryId: "sparse-demo" },
	parameters: {
		docs: {
			description: {
				component:
					"Opens sparse checkout for the current saved repository. A null repositoryId disables the toolbar button. Press Enter to open it. Restoring all tracked files requires a second decision. Escape cancels the review or closes the panel and restores focus. Changing tabs discards the previous review. The isolated repository here only changes in memory.",
			},
		},
	},
} satisfies Meta<typeof SparseCheckoutManager>;
export default meta;
type Story = StoryObj<typeof meta>;

export const ReviewAndRetry: Story = {
	beforeEach: () =>
		showSparse("sparse-demo", { text: "src", reject: "Disable" }),
	play: async ({ canvas, canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		const trigger = canvas.getByRole("button", {
			name: "Manage sparse checkout",
		});
		trigger.focus();
		await userEvent.keyboard("{Enter}");
		const dialog = await body.findByRole("dialog", { name: "Sparse checkout" });
		await expectFullyVisible(dialog);
		const restore = await body.findByRole("button", {
			name: "Restore full checkout",
		});
		await expectZoomedDialogFits(dialog);
		await userEvent.click(restore);
		const firstReview = await body.findByRole("alertdialog");
		await expectFullyVisible(firstReview);
		const first = within(firstReview);
		await expectFocused(
			first.getByRole("button", { name: "Keep sparse checkout" }),
		);
		await userEvent.keyboard("{Escape}");
		await expectFocused(restore);
		await userEvent.keyboard("{Enter}");
		const review = await body.findByRole("alertdialog");
		await expectFullyVisible(review);
		await expectZoomedDialogFits(review);
		const prompt = within(review);
		await expectFocused(
			prompt.getByRole("button", { name: "Keep sparse checkout" }),
		);
		await userEvent.tab();
		await expectFocused(
			prompt.getByRole("button", { name: "Restore all files" }),
		);
		await userEvent.keyboard("{Enter}");
		await expect(await prompt.findByRole("alert")).toHaveTextContent("locked");
		await expectFocused(
			prompt.getByRole("button", { name: "Keep sparse checkout" }),
		);
		await userEvent.click(
			prompt.getByRole("button", { name: "Restore all files" }),
		);
		await waitFor(() => expect(body.queryByRole("alertdialog")).toBeNull());
		await expectFocused(body.getByRole("textbox", { name: "Directories" }));
		await expect(restore).toBeDisabled();
		await expect(body.getByText("Full working tree active")).toBeVisible();
		await userEvent.keyboard("{Escape}");
		await expectFocused(trigger);
		await expectOverlayCleanup(canvasElement);
	},
};

export const NoCheckout: Story = {
	args: { repositoryId: null },
	play: async ({ canvas }) => {
		await expect(
			canvas.getByRole("button", { name: "Manage sparse checkout" }),
		).toBeDisabled();
	},
};
