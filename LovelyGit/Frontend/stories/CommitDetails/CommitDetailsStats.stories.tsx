import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { CommitDetailsStats } from "@/components/CommitDetails/CommitDetailsStats";

const meta = {
	title: "Commit details/CommitDetailsStats",
	component: CommitDetailsStats,
	parameters: {
		docs: {
			description: {
				component:
					"Summarizes the selected parent comparison. Deferred totals stay distinct from zero additions and deletions.",
			},
		},
	},
	args: {
		fileCount: 2,
		hasLineStats: true,
		stats: { additions: 12, deletions: 3 },
	},
} satisfies Meta<typeof CommitDetailsStats>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Counted: Story = {
	play: async ({ canvas }) => {
		await expect(canvas.getByText("+12")).toBeVisible();
		await expect(canvas.getByText("-3")).toBeVisible();
	},
};
export const Deferred: Story = {
	args: { fileCount: 24000, hasLineStats: false },
	play: async ({ canvas }) => {
		await expect(canvas.getAllByText("Deferred")).toHaveLength(2);
		await expect(canvas.queryByText("+12")).not.toBeInTheDocument();
	},
};
