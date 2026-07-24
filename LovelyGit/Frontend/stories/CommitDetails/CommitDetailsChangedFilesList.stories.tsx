import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { CommitDetailsChangedFilesList } from "@/components/CommitDetails/CommitDetailsChangedFilesList";
import { commit } from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitDetailsChangedFilesList",
	component: CommitDetailsChangedFilesList,
	parameters: {
		docs: {
			description: {
				component:
					"Presents the files changed against one selected parent. Large lists use a virtualized viewport. An empty comparison explains why no rows are shown.",
			},
		},
	},
	args: {
		files: commit.changedFiles,
		hasLineStats: true,
		onOpenHistory: fn(),
		onOpenBlame: fn(),
		onSelectFile: fn(),
	},
} satisfies Meta<typeof CommitDetailsChangedFilesList>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Files: Story = {
	play: async ({ canvas, args, userEvent }) => {
		await expect(
			canvas.getByRole("list", { name: "Changed files" }),
		).toBeVisible();
		await userEvent.click(canvas.getByRole("button", { name: /Focus.tsx/ }));
		await expect(args.onSelectFile).toHaveBeenCalledWith(args.files[0]);
	},
};
export const Empty: Story = {
	args: { files: [] },
	play: async ({ canvas }) => {
		await expect(
			canvas.getByRole("region", { name: "Changed files" }),
		).toHaveTextContent("No files changed");
	},
};
