import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor, within } from "storybook/test";
import { StashDialog } from "@/components/WorkingChanges/StashDialog";
import { recentWork, startStashTrial } from "../../.storybook/stashFixture";
import {
	expectFits,
	expectFocused,
	expectFullyVisible,
	expectOverlayCleanup,
	expectZoomedDialogFits,
} from "../checks";

const meta = {
	title: "Working changes/StashDialog",
	component: StashDialog,
	args: {
		canCreate: false,
		repositoryId: "review-stash",
		onRepositoryChanged: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Save all changes or selected files, or review a saved stash. Reload saved stashes checks the latest numbers after another client makes a change. A mismatched commit cancels the action and refreshes the list. Select the intended entry again. If a command times out, check Git before retrying. When removal fails after Pop or Branch, focus moves to Reload saved stashes. Press Enter after reviewing your files. The restored commit stays marked until you close the dialog. Inspect and Delete remain available.",
			},
		},
	},
} satisfies Meta<typeof StashDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

export const ChangedBeforeDelete: Story = {
	beforeEach: () => startStashTrial("review-stash", "review"),
	play: async ({ args, canvas, canvasElement, userEvent }) => {
		const trigger = canvas.getByRole("button", { name: "Stash" });
		await userEvent.click(trigger);
		const body = within(canvasElement.ownerDocument.body);
		const dialog = await body.findByRole("dialog");
		await expectFullyVisible(dialog);
		await expectZoomedDialogFits(dialog);
		await userEvent.click(
			await body.findByRole("button", { name: "Delete stash@{0}" }),
		);
		const alert = await body.findByRole("alertdialog");
		await expectFullyVisible(alert);
		await userEvent.click(
			within(alert).getByRole("button", { name: "Delete stash" }),
		);
		await expect(await body.findByRole("alert")).toHaveTextContent(
			"No action was taken",
		);
		await expect(body.getByText(recentWork.message)).toBeVisible();
		await expect(
			body.getByRole("button", { name: "Delete stash@{1}" }),
		).toBeEnabled();
		await expect(args.onRepositoryChanged).not.toHaveBeenCalled();
		await expectFits(dialog);
	},
};
export const Reconnected: Story = {
	args: { repositoryId: "offline-stash" },
	beforeEach: () => startStashTrial("offline-stash", "offline"),
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		const trigger = canvas.getByRole("button", { name: "Stash" });
		await userEvent.click(trigger);
		const body = within(canvasElement.ownerDocument.body);
		await expect(await body.findByRole("alert")).toHaveTextContent(
			"checkout is offline",
		);
		await userEvent.click(
			body.getByRole("button", { name: "Reload saved stashes" }),
		);
		const inspect = await body.findByRole("button", {
			name: "Inspect stash@{0}",
		});
		await userEvent.click(inspect);
		await expectFullyVisible(
			await body.findByRole("heading", { name: "Inspect stash@{0}" }),
		);
		await userEvent.keyboard("{Escape}");
		await expectFocused(inspect);
		await userEvent.keyboard("{Escape}");
		await expectOverlayCleanup(canvasElement);
		await expectFocused(trigger);
		await expect(args.onRepositoryChanged).not.toHaveBeenCalled();
	},
};
export const RetryAfterLock: Story = {
	args: { repositoryId: "locked-stash" },
	beforeEach: () => startStashTrial("locked-stash", "locked"),
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		await userEvent.click(canvas.getByRole("button", { name: "Stash" }));
		const body = within(canvasElement.ownerDocument.body);
		await userEvent.click(
			await body.findByRole("button", { name: "Delete stash@{0}" }),
		);
		const dialog = await body.findByRole("alertdialog");
		await expectFullyVisible(dialog);
		const confirm = within(dialog).getByRole("button", {
			name: "Delete stash",
		});
		await userEvent.click(confirm);
		await waitFor(() => expect(confirm).toBeEnabled());
		await expect(args.onRepositoryChanged).not.toHaveBeenCalled();
		await userEvent.click(confirm);
		await waitFor(() =>
			expect(args.onRepositoryChanged).toHaveBeenCalledOnce(),
		);
		await expect(await body.findByText("No saved stashes")).toBeVisible();
		await waitFor(() => expect(body.queryByRole("alertdialog")).toBeNull());
	},
};

export const RestoredWithCleanupPending: Story = {
	globals: { theme: "Midnight" },
	args: { repositoryId: "restored-stash", canCreate: true },
	beforeEach: () => startStashTrial("restored-stash", "restored"),
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		await userEvent.click(canvas.getByRole("button", { name: "Stash" }));
		const body = within(canvasElement.ownerDocument.body);
		await userEvent.click(
			await body.findByRole("button", { name: "Pop stash@{0}" }),
		);
		const warning = await body.findByRole("alert");
		await expectFullyVisible(warning);
		await expect(warning).toHaveTextContent("already applied");
		await expect(body.queryByRole("article")).toBeNull();
		await expect(
			body.getByRole("button", { name: "Stash changes" }),
		).toBeDisabled();
		await expectFocused(
			body.getByRole("button", { name: "Reload saved stashes" }),
		);
		await expect(args.onRepositoryChanged).toHaveBeenCalledOnce();
		await userEvent.click(body.getByRole("button", { name: "Git details" }));
		await expect(body.getByText(/Git could not lock/)).toBeVisible();
		const dialog = body.getByRole("dialog");
		await expectZoomedDialogFits(dialog);
		await expectFits(dialog);
	},
};

export const RestoredOnBranch: Story = {
	args: { repositoryId: "restored-branch" },
	beforeEach: () => startStashTrial("restored-branch", "restored"),
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		await userEvent.click(canvas.getByRole("button", { name: "Stash" }));
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(
			await body.findByRole("dialog", { name: "Stashes" }),
		);
		await userEvent.click(
			await body.findByRole("button", { name: "Branch from stash@{0}" }),
		);
		const name = await body.findByRole("textbox", { name: "Branch name" });
		await expectFullyVisible(name);
		await expectFocused(name);
		await userEvent.keyboard("feature/recover");
		await expect(name).toHaveValue("feature/recover");
		await userEvent.click(
			body.getByRole("button", { name: "Create and restore" }),
		);
		await expect(await body.findByRole("alert")).toHaveTextContent(
			"feature/recover",
		);
		await expectFocused(
			body.getByRole("button", { name: "Reload saved stashes" }),
		);
		await userEvent.keyboard("{Enter}");
		await expect(await body.findByText("Already applied")).toBeVisible();
		await expect(
			body.getByRole("button", { name: "Pop stash@{1}" }),
		).toBeDisabled();
		await expect(
			body.getByRole("button", { name: "Inspect stash@{1}" }),
		).toBeEnabled();
		await expect(
			body.getByRole("button", { name: "Pop stash@{0}" }),
		).toBeEnabled();
		await expect(args.onRepositoryChanged).toHaveBeenCalledOnce();
		await waitFor(() => expect(body.getAllByRole("dialog")).toHaveLength(1));
		await expectFits(body.getByRole("dialog", { name: "Stashes" }));
	},
};
