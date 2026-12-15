import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { CommitChangedFileStats } from "@/components/CommitDetails/CommitChangedFileStats";
import { commit } from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitChangedFileStats",
	component: CommitChangedFileStats,
	parameters: {
		docs: {
			description: {
				component:
					"Shows additions and deletions with signs and equivalent text for assistive technology. Hide the counts while totals are deferred.",
			},
		},
	},
	args: { file: commit.changedFiles[0], visible: true },
} satisfies Meta<typeof CommitChangedFileStats>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Counts: Story = {
	play: async ({ canvas }) => {
		await expect(canvas.getByText("+12")).toBeVisible();
		await expect(canvas.getByText(/12 additions/)).toBeInTheDocument();
		await expect(canvas.getByText(/3 deletions/)).toBeInTheDocument();
	},
};

export const Midnight: Story = {
	...Counts,
	globals: { theme: "Midnight" },
};
