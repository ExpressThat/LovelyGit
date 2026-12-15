import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor, within } from "storybook/test";
import { CheckoutTagDialog } from "@/components/CommitGraph/components/CheckoutTagDialog";
import {
	harborAnnotation,
	harborCommit,
	restoreTag,
	tagTrial,
} from "../../.storybook/tagCheckoutFixture";
import {
	expectFits,
	expectFocused,
	expectFullyVisible,
	expectZoomedDialogFits,
} from "../checks";

const meta = {
	title: "Commit graph/CheckoutTagDialog",
	component: CheckoutTagDialog,
	args: {
		tagName: "harbor",
		commitHash: harborAnnotation,
		repositoryId: "review",
		onClose: fn(),
		onRepositoryChanged: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Confirm a detached checkout for the displayed tag and full commit ID. Cancel receives focus. Press Escape to dismiss or Tab and Enter to check out. The dialog stays locked while Git runs. If the tag moved, close and reopen it to inspect the new target. Retry uses the original commit.",
			},
		},
	},
} satisfies Meta<typeof CheckoutTagDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

async function confirmation(canvasElement: HTMLElement) {
	const dialog = await within(canvasElement.ownerDocument.body).findByRole(
		"dialog",
		{ name: "Check out tag?" },
	);
	await expectFullyVisible(dialog);
	await expectFullyVisible(within(dialog).getByText("Commit"));
	return dialog;
}

export const Review: Story = {
	beforeEach: () => tagTrial("review", "ready"),
	play: async ({ canvasElement, args, userEvent }) => {
		const dialog = await confirmation(canvasElement);
		await expectFocused(within(dialog).getByRole("button", { name: "Cancel" }));
		await expect(await within(dialog).findByText(harborCommit)).toBeVisible();
		await expect(
			within(dialog).getByText("Publish the evening crossing schedule"),
		).toBeVisible();
		await userEvent.keyboard("{Escape}");
		await expect(args.onClose).toHaveBeenCalledOnce();
		await expect(args.onRepositoryChanged).not.toHaveBeenCalled();
	},
};

export const LongTag: Story = {
	args: {
		tagName: `production/${"west".repeat(32)}`,
		commitHash: "b".repeat(64),
	},
	globals: { theme: "Midnight" },
	play: async ({ canvasElement, args }) => {
		const dialog = await confirmation(canvasElement);
		await expectFits(dialog);
		await expectFits(within(dialog).getByText(args.tagName));
		await expectFits(await within(dialog).findByText(args.commitHash));
		await expectZoomedDialogFits(dialog);
	},
};

export const Unavailable: Story = {
	args: { repositoryId: null },
	play: async ({ canvasElement }) => {
		const dialog = within(await confirmation(canvasElement));
		await expect(dialog.getByRole("alert")).toHaveTextContent(
			"Select a repository",
		);
		await expect(
			dialog.getByRole("button", { name: "Checkout detached" }),
		).toBeDisabled();
	},
};

export const ReadingTag: Story = {
	args: { repositoryId: "loading" },
	play: async ({ canvasElement }) => {
		const dialog = within(await confirmation(canvasElement));
		await expect(dialog.getByRole("status")).toHaveTextContent(
			"Reading tagged commit",
		);
		await expect(
			dialog.getByRole("button", { name: "Checkout detached" }),
		).toBeDisabled();
		await expect(dialog.getByRole("button", { name: "Cancel" })).toBeEnabled();
	},
};
export const Offline: Story = {
	args: { repositoryId: "offline" },
	play: async ({ canvasElement }) => {
		const dialog = within(await confirmation(canvasElement));
		await expect(await dialog.findByRole("alert")).toHaveTextContent("offline");
		await expect(
			dialog.getByRole("button", { name: "Retry review" }),
		).toBeEnabled();
		await expect(
			dialog.queryByRole("button", { name: "Checkout detached" }),
		).toBeNull();
	},
};
export const Pending: Story = {
	args: { repositoryId: "pending" },
	beforeEach: () => tagTrial("pending", "pending"),
	play: async ({ canvasElement, userEvent, args }) => {
		const dialog = within(await confirmation(canvasElement));
		await expectFullyVisible(await dialog.findByText(harborCommit));
		await userEvent.click(
			dialog.getByRole("button", { name: "Checkout detached" }),
		);
		await expect(await dialog.findByRole("status")).toHaveTextContent(
			"Checking out harbor",
		);
		await expect(
			dialog.getByRole("button", { name: "Checking out" }),
		).toBeDisabled();
		await expect(dialog.getByRole("button", { name: "Cancel" })).toBeDisabled();
		await userEvent.keyboard("{Escape}");
		await expect(args.onClose).not.toHaveBeenCalled();
		await expect(args.onRepositoryChanged).not.toHaveBeenCalled();
	},
};

export const MovedTag: Story = {
	globals: { theme: "Midnight" },
	args: { repositoryId: "moved" },
	beforeEach: () => tagTrial("moved", "moved"),
	play: async ({ canvasElement, userEvent, args }) => {
		const dialog = within(await confirmation(canvasElement));
		await expectFullyVisible(await dialog.findByText(harborCommit));
		const confirm = dialog.getByRole("button", { name: "Checkout detached" });
		await userEvent.click(confirm);
		await expect(await dialog.findByRole("alert")).toHaveTextContent("moved");
		await expectFocused(dialog.getByRole("button", { name: "Cancel" }));
		await expect(confirm).toBeEnabled();
		await expect(args.onRepositoryChanged).not.toHaveBeenCalled();
		await expect(args.onClose).not.toHaveBeenCalled();
		restoreTag("moved");
		await userEvent.click(confirm);
		await waitFor(() =>
			expect(args.onRepositoryChanged).toHaveBeenCalledOnce(),
		);
		await expect(args.onClose).toHaveBeenCalledOnce();
	},
};
