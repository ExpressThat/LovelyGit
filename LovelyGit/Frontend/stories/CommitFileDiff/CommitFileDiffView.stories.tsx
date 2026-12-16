import type { Meta, StoryObj } from "@storybook/react-vite";
import { useState } from "react";
import { expect, fn } from "storybook/test";
import { CommitFileDiffView } from "@/components/CommitFileDiff/CommitFileDiffView";
import { Button } from "@/components/ui/button";
import { invalidateCommitFileDiffs } from "@/lib/commitFileDiffCache";
import { resetDiff } from "../../.storybook/diffFixture";
import {
	expectFits,
	expectFocused,
	expectPointerTarget,
	expectZoomedDialogFits,
} from "../checks";

const file = {
	path: "harbor/map.txt",
	oldPath: null,
	status: "Added",
	additions: 2,
	deletions: 0,
	isBinary: false,
};

const meta = {
	title: "History/CommitFileDiffView",
	component: CommitFileDiffView,
	args: {
		commitHash: "abc123",
		parentIndex: 0,
		repositoryId: "history-added",
		file,
		onClose: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Reviews a changed file in a saved repository. Supply the target commit hash, the file with both paths for a rename, and the parent index or an explicit comparison commit. Set showFileStats to false when totals are unavailable. Close diff receives focus on entry. Tab moves through the display controls. Retry loads the same comparison and returns focus to Close diff. Escape calls onClose and restores the opener when the parent unmounts the viewer. Loading, binary files and unchanged renames have distinct messages.",
			},
		},
	},
	beforeEach: ({ args }) => {
		const id = args.repositoryId;
		invalidateCommitFileDiffs(id);
		const cleanup = resetDiff(id);
		return () => {
			invalidateCommitFileDiffs(id);
			cleanup();
		};
	},
	render: function Review(args) {
		const [open, setOpen] = useState(args.repositoryId !== "history-loading");
		return (
			<div
				className="flex h-[min(420px,75vh)] w-full flex-col"
				style={{ maxWidth: args.repositoryId === "history-retry" ? 320 : 780 }}
			>
				<Button
					className={open ? "sr-only" : ""}
					tabIndex={open ? -1 : 0}
					onClick={() => setOpen(true)}
				>
					Review file
				</Button>
				{open ? (
					<CommitFileDiffView
						{...args}
						onClose={() => {
							setOpen(false);
							args.onClose();
						}}
					/>
				) : null}
			</div>
		);
	},
} satisfies Meta<typeof CommitFileDiffView>;
export default meta;
type Story = StoryObj<typeof meta>;
const close = { name: "Close diff" };

export const AddedLines: Story = {
	play: async ({ canvas, userEvent }) => {
		await expectFocused(canvas.getByRole("button", close));
		const region = canvas.getByRole("region", { name: file.path });
		await expect(await canvas.findByText("West pier")).toBeVisible();
		await userEvent.tab();
		await expectFocused(canvas.getByRole("button", { name: "Side by side" }));
		await expectFits(region);
	},
};

export const CancelWhileLoading: Story = {
	args: { repositoryId: "history-loading" },
	play: async ({ canvas, userEvent, args }) => {
		const trigger = canvas.getByRole("button", { name: "Review file" });
		await userEvent.click(trigger);
		await expect(
			canvas.getByRole("status", { name: "Loading file diff" }),
		).toBeVisible();
		await expectFocused(canvas.getByRole("button", close));
		await userEvent.keyboard("{Escape}");
		await expectFocused(trigger);
		await expect(canvas.queryByRole("status")).toBeNull();
		await expect(args.onClose).toHaveBeenCalledOnce();
	},
};

export const RetryNarrow: Story = {
	globals: { theme: "Midnight" },
	args: {
		repositoryId: "history-retry",
		file: { ...file, additions: 0, hasLineStats: false },
	},
	play: async ({ canvas, userEvent }) => {
		const alert = await canvas.findByRole("alert");
		await expect(alert).toHaveTextContent("Reconnect the drive");
		await expect(canvas.queryByText("+0 -0")).toBeNull();
		await expectFits(alert);
		await expectZoomedDialogFits(alert);
		const retry = canvas.getByRole("button", { name: "Retry" });
		await expectPointerTarget(retry);
		retry.focus();
		await userEvent.keyboard("{Enter}");
		await expect(await canvas.findByText("East pier")).toBeVisible();
		await expect(canvas.queryByText("+0 -0")).toBeNull();
		await expect(canvas.queryByRole("alert")).toBeNull();
		await expectFocused(canvas.getByRole("button", close));
	},
};

export const PathOnly: Story = {
	args: {
		repositoryId: "history-rename",
		file: { ...file, oldPath: "map.txt", status: "Renamed", additions: 0 },
	},
	play: async ({ canvas }) => {
		await expect(
			canvas.getByRole("region", { name: "map.txt → harbor/map.txt" }),
		).toBeVisible();
		await expect(
			await canvas.findByText(/only the path changed/),
		).toBeVisible();
		await expect(canvas.queryByRole("toolbar")).toBeNull();
	},
};

export const BinaryFile: Story = {
	globals: { theme: "Midnight" },
	args: {
		repositoryId: "history-binary",
		file: { ...file, path: "map.png", isBinary: true, additions: 0 },
		showFileStats: false,
	},
	play: async ({ canvas }) => {
		await expect(
			await canvas.findByText("Binary file diff is not available."),
		).toBeVisible();
		await expect(canvas.queryByRole("toolbar")).toBeNull();
	},
};
