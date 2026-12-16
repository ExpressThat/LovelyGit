import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { CommitDetails } from "@/components/CommitDetails/CommitDetails";
import { invalidateCommitDetails } from "@/lib/commitDetailsCache";
import { resetDiff } from "../../.storybook/diffFixture";
import { expectFocused, expectPointerTarget } from "../checks";
import { commit } from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitDetails",
	component: CommitDetails,
	parameters: {
		docs: {
			description: {
				component:
					"Loads metadata, references and changed files for the selected repository, commit and parent index. Selecting a file requests a diff for that parent. When a Git object is unavailable the list stays usable. Tab to Retry and press Enter to refresh the totals. Failure returns focus to Retry and recovery focuses the commit title.",
			},
		},
	},
	args: {
		commitHash: commit.hash,
		repositoryId: "story-commit",
		parentIndex: 0,
		onParentIndexChange: fn(),
		onOpenFileHistory: fn(),
		onOpenFileBlame: fn(),
		onSelectFile: fn(),
	},
} satisfies Meta<typeof CommitDetails>;
export default meta;
type Story = StoryObj<typeof meta>;

export const MissingObjects: Story = {
	globals: { theme: "Midnight" },
	args: { repositoryId: "history-partial" },
	beforeEach: ({ args }) => {
		invalidateCommitDetails(args.repositoryId);
		const cleanup = resetDiff(args.repositoryId);
		return () => {
			invalidateCommitDetails(args.repositoryId);
			cleanup();
		};
	},
	play: async ({ canvas, userEvent }) => {
		await expect(await canvas.findByRole("alert")).toHaveTextContent(
			"Line totals unavailable",
		);
		await expect(
			canvas.getByRole("button", { name: /Focus.tsx/ }),
		).toBeEnabled();
		await expect(canvas.queryByText("+12")).toBeNull();
		const retry = canvas.getByRole("button", { name: "Retry" });
		await expectPointerTarget(retry);
		retry.focus();
		await userEvent.keyboard("{Enter}");
		await expectFocused(
			await canvas.findByRole("heading", { name: commit.subject }),
		);
		await expect(canvas.queryByRole("alert")).toBeNull();
		await expect(canvas.getAllByText("+12").length).toBeGreaterThan(0);
	},
};

export const Inspect: Story = {
	play: async ({ canvas, args, userEvent }) => {
		await expect(
			await canvas.findByRole("heading", { name: commit.subject }),
		).toBeVisible();
		await userEvent.click(canvas.getByRole("button", { name: /Focus.tsx/ }));
		await expect(args.onSelectFile).toHaveBeenCalledWith(
			commit.changedFiles[0],
		);
	},
};
