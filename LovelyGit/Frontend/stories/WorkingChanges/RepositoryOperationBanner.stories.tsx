import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor, within } from "storybook/test";
import { RepositoryOperationBanner } from "@/components/WorkingChanges/RepositoryOperationBanner";
import { startOperationTrial } from "../../.storybook/operationFixture";
import {
	expectFocused,
	expectFullyVisible,
	expectOverlayCleanup,
} from "../checks";

const meta = {
	title: "Working changes/RepositoryOperationBanner",
	component: RepositoryOperationBanner,
	args: {
		conflictCount: 1,
		workingTreeCount: 1,
		workingTreeRevision: null,
		repositoryId: "idle",
		onRepositoryChanged: fn(),
		onRefresh: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Shows the operation reported for this repository and working tree revision. Continue requires all conflicts to be staged. Abort asks for confirmation and waits for Git. Keep resolving receives focus. Escape cancels before the command starts. Completion refreshes the working tree and history.",
			},
		},
	},
	render: (args) => (
		<div className="w-80 max-w-full text-foreground">
			<RepositoryOperationBanner {...args} />
		</div>
	),
} satisfies Meta<typeof RepositoryOperationBanner>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Idle: Story = {
	play: async ({ canvas }) => {
		await expect(canvas.queryByRole("button")).toBeNull();
		await expect(canvas.queryByRole("alert")).toBeNull();
	},
};

export const Cancel: Story = {
	args: { repositoryId: "cancel" },
	beforeEach: () => startOperationTrial("cancel", "merge"),
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		const abort = await canvas.findByRole("button", { name: "Abort merge" });
		await expect(
			canvas.getByRole("button", { name: /Resolve and stage/ }),
		).toBeDisabled();
		await userEvent.click(abort);
		const dialog = await within(canvasElement.ownerDocument.body).findByRole(
			"alertdialog",
		);
		await expectFullyVisible(dialog);
		await expectFocused(
			within(dialog).getByRole("button", { name: "Keep resolving" }),
		);
		await userEvent.keyboard("{Escape}");
		await expectOverlayCleanup(canvasElement);
		await expectFocused(abort);
		await expect(args.onRefresh).not.toHaveBeenCalled();
	},
};

export const RetryAfterLock: Story = {
	args: { repositoryId: "lock" },
	beforeEach: () => startOperationTrial("lock", "retry"),
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		await userEvent.click(
			await canvas.findByRole("button", { name: "Abort merge" }),
		);
		const dialog = within(
			await within(canvasElement.ownerDocument.body).findByRole("alertdialog"),
		);
		const confirm = () => dialog.getByRole("button", { name: "Abort merge" });
		await userEvent.click(confirm());
		await expect(await dialog.findByRole("alert")).toHaveTextContent(
			"Another Git process",
		);
		await expect(args.onRefresh).not.toHaveBeenCalled();
		await waitFor(() => expect(confirm()).toBeEnabled());
		await userEvent.click(confirm());
		await waitFor(() => expect(args.onRefresh).toHaveBeenCalledOnce());
		await expectOverlayCleanup(canvasElement);
		await expect(canvas.queryByRole("status")).toBeNull();
	},
};

export const WaitingForGit: Story = {
	args: { repositoryId: "pending" },
	beforeEach: () => startOperationTrial("pending", "pending"),
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		await userEvent.click(
			await canvas.findByRole("button", { name: "Abort merge" }),
		);
		const dialog = await within(canvasElement.ownerDocument.body).findByRole(
			"alertdialog",
		);
		await expectFullyVisible(dialog);
		await userEvent.click(
			within(dialog).getByRole("button", { name: "Abort merge" }),
		);
		await userEvent.keyboard("{Escape}");
		await expect(
			within(dialog).getByRole("button", { name: "Aborting" }),
		).toBeDisabled();
		await expect(
			within(dialog).getByRole("button", { name: "Keep resolving" }),
		).toBeDisabled();
		await expect(args.onRepositoryChanged).not.toHaveBeenCalled();
	},
};

export const Reconnected: Story = {
	args: { repositoryId: "offline", conflictCount: 0 },
	beforeEach: () => startOperationTrial("offline", "offline"),
	play: async ({ canvas, userEvent, args }) => {
		await expect(await canvas.findByRole("alert")).toHaveTextContent(
			"checkout is unavailable",
		);
		await userEvent.click(
			canvas.getByRole("button", { name: "Retry operation check" }),
		);
		await userEvent.click(
			await canvas.findByRole("button", { name: "Continue merge" }),
		);
		await waitFor(() =>
			expect(args.onRepositoryChanged).toHaveBeenCalledOnce(),
		);
		await expect(canvas.queryByRole("status")).toBeNull();
	},
};
