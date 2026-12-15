import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { AuthorCell } from "@/components/CommitGraph/components/AuthorCell";
import { mergeRow } from "../fixtures/graph";

const meta = {
	title: "Commit graph/AuthorCell",
	component: AuthorCell,
	parameters: {
		docs: {
			description: {
				component:
					"Shows the author and local timestamp from the graph row. The title retains the email and date when the column truncates. This label shares the commit button's keyboard focus.",
			},
		},
	},
	args: { row: mergeRow },
	render: (args) => (
		<div className="w-24 bg-accent">
			<AuthorCell {...args} />
		</div>
	),
} satisfies Meta<typeof AuthorCell>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Narrow: Story = {
	play: async ({ canvas }) => {
		const author = canvas.getByTitle(/Jo Ellis <jo@example.test>/);
		const date = new Date(mergeRow.commit.date * 1000).toLocaleString();
		await expect(author).toHaveTextContent(date);
		await expect(author.title).toContain(date);
	},
};

export const Unknown: Story = {
	args: {
		row: {
			...mergeRow,
			commit: { ...mergeRow.commit, email: "", date: 8640000000001 },
		},
	},
	play: async ({ canvas }) => {
		await expect(
			canvas.getByTitle("Jo Ellis <unknown> · Invalid timestamp"),
		).toBeVisible();
	},
};
