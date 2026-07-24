import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { CommitChangedFileRow } from "@/components/CommitDetails/CommitChangedFileRow";
import { commit } from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitChangedFileRow",
	component: CommitChangedFileRow,
	parameters: {
		docs: {
			description: {
				component:
					"Opens a file diff. The accessible name includes the original path for a rename. The history menu uses the current path.",
			},
		},
	},
	args: {
		file: commit.changedFiles[1],
		index: 0,
		hasLineStats: true,
		onOpenHistory: fn(),
		onOpenBlame: fn(),
		onSelectFile: fn(),
	},
} satisfies Meta<typeof CommitChangedFileRow>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Rename: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const file = canvas.getByRole("button", { name: /guide.md.*日本語.md/ });
		file.focus();
		await userEvent.keyboard("{Enter}");
		await expect(args.onSelectFile).toHaveBeenCalledWith(args.file);
		await expect(args.onOpenHistory).not.toHaveBeenCalled();
	},
};
