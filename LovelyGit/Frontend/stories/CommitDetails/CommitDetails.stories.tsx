import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { CommitDetails } from "@/components/CommitDetails/CommitDetails";
import { commit } from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitDetails",
	component: CommitDetails,
	parameters: {
		docs: {
			description: {
				component:
					"Loads metadata, references and changed files through the isolated story bridge. Selecting a file requests a diff for the chosen parent.",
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
