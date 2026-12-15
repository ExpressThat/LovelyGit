import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor } from "storybook/test";
import { WorkingTreeFileDiffView } from "@/components/WorkingChanges/WorkingTreeFileDiffView";
import { file } from "@/test/workingDiff";
import { releaseDiff, resetDiff } from "../../.storybook/diffFixture";
import { expectFits, expectFocused, expectPointerTarget } from "../checks";

const meta = {
	title: "Working changes/WorkingTreeFileDiffView",
	component: WorkingTreeFileDiffView,
	args: {
		file: file({ group: "Untracked", path: "piers.txt", status: "Added" }),
		repositoryId: "diff-review",
		onClose: fn(),
		onChange: fn(),
	},
	beforeEach: ({ args }) => resetDiff(args.repositoryId),
	decorators: [
		(Story) => (
			<div className="h-[420px] max-w-full">
				<Story />
			</div>
		),
	],
	parameters: {
		docs: {
			description: {
				component:
					"Review a working file by repository ID and file group. Tab to a line or hunk and press Enter. After Git confirms, the comparison reloads and focus returns to the scrollable diff or the completion button. Retry only reloads the comparison. onChange refreshes the file list and onClose returns to Working Changes. Close diff is available during loading and pending writes.",
			},
		},
	},
} satisfies Meta<typeof WorkingTreeFileDiffView>;
export default meta;
type Story = StoryObj<typeof meta>;

const first = "Stage addition at line 1";
const second = "Stage addition at line 2";
export const ContinueStaging: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const action = await canvas.findByRole("button", { name: first });
		await expectPointerTarget(action);
		action.focus();
		await userEvent.keyboard("{Enter}");
		const region = await canvas.findByRole("region", {
			name: "Side-by-side file diff",
		});
		await expectFocused(region);
		await expect(canvas.queryByRole("button", { name: first })).toBeNull();
		await expect(canvas.getByText("Unstaged")).toBeInTheDocument();
		await userEvent.click(await canvas.findByRole("button", { name: second }));
		const back = await canvas.findByRole("button", {
			name: "Back to working changes",
		});
		await expectFocused(back);
		await expect(canvas.queryByRole("toolbar")).toBeNull();
		await expect(canvas.queryByText("Unstaged")).toBeNull();
		await expect(canvas.getByRole("status")).toHaveTextContent(
			"Selection staged",
		);
		await expect(args.onChange).toHaveBeenCalledTimes(2);
		await userEvent.keyboard("{Enter}");
		await expect(args.onClose).toHaveBeenCalledOnce();
	},
};

export const PendingCompactWrite: Story = {
	args: { repositoryId: "diff-write" },
	globals: { theme: "Midnight" },
	play: async ({ canvas, userEvent, args }) => {
		const action = await canvas.findByRole("button", { name: first });
		await userEvent.click(action);
		await expect(action).toBeDisabled();
		await expect(canvas.getByRole("button", { name: second })).toBeDisabled();
		await expect(canvas.getByRole("status")).toHaveTextContent(
			"Updating selection",
		);
		await expect(
			canvas.getByRole("button", { name: "Close diff" }),
		).toBeEnabled();
		releaseDiff(args.repositoryId);
		await waitFor(() =>
			expect(canvas.getByRole("button", { name: second })).toBeEnabled(),
		);
		await expect(canvas.queryByRole("button", { name: first })).toBeNull();
	},
};

export const RefreshAfterWrite: Story = {
	args: { repositoryId: "diff-retry" },
	play: async ({ canvas, userEvent, args }) => {
		await userEvent.click(await canvas.findByRole("button", { name: first }));
		await expect(await canvas.findByRole("alert")).toHaveTextContent(
			"Selection staged",
		);
		await expectFocused(canvas.getByRole("button", { name: "Retry" }));
		await userEvent.keyboard("{Enter}");
		await expect(
			await canvas.findByRole("button", { name: second }),
		).toBeEnabled();
		await expect(args.onChange).toHaveBeenCalledOnce();
	},
};

export const StaleSelection: Story = {
	args: { repositoryId: "diff-stale" },
	decorators: [
		(Story) => (
			<div style={{ width: 360, maxWidth: "100%", zoom: 1.25 }}>
				<Story />
			</div>
		),
	],
	play: async ({ canvas, userEvent, args }) => {
		await userEvent.click(await canvas.findByRole("button", { name: first }));
		const message = await canvas.findByRole("alert");
		await expectFits(message);
		await expect(message).toHaveTextContent("The file changed");
		await expect(args.onChange).not.toHaveBeenCalled();
		await expectFocused(canvas.getByRole("button", { name: "Retry" }));
	},
};

export const UnstageHunk: Story = {
	args: {
		repositoryId: "diff-unstage",
		file: file({ status: "Added", path: "piers.txt" }),
	},
	play: async ({ canvas, userEvent }) => {
		await userEvent.click(
			await canvas.findByRole("button", {
				name: /Unstage hunk starting at line 1/,
			}),
		);
		await expect(
			await canvas.findByRole("heading", { name: "Selection unstaged" }),
		).toBeVisible();
	},
};

export const Loading: Story = {
	args: { repositoryId: "diff-loading" },
	play: async ({ canvas, args, userEvent }) => {
		await expect(canvas.getByRole("status")).toHaveTextContent("Loading diff");
		await userEvent.click(canvas.getByRole("button", { name: "Close diff" }));
		await expect(args.onClose).toHaveBeenCalledOnce();
	},
};
export const NoChanges: Story = {
	args: { repositoryId: "diff-empty" },
	play: async ({ canvas }) => {
		await expect(
			await canvas.findByText("No textual differences."),
		).toBeVisible();
		await expect(canvas.queryByRole("button", { name: first })).toBeNull();
	},
};
export const Binary: Story = {
	args: { repositoryId: "diff-binary" },
	play: async ({ canvas }) => {
		await expect(
			await canvas.findByText("Binary file diff is not available."),
		).toBeVisible();
		await expect(canvas.queryByRole("toolbar")).toBeNull();
	},
};
