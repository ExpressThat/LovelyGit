import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { CommitMessage } from "@/components/CommitGraph/components/CommitMessage";
import { expectFits } from "../checks";
import { mergeRow } from "../fixtures/graph";

const meta = {
	title: "Commit graph/CommitMessage",
	component: CommitMessage,
	parameters: {
		docs: {
			description: {
				component:
					"Shows the recorded subject, with distinct merge and signature markers. Branch tips can move independently of a commit. The surrounding row handles keyboard selection. Hover for the subject preview.",
			},
		},
	},
	args: { row: mergeRow },
	render: (args) => (
		<div className="w-36">
			<CommitMessage {...args} />
		</div>
	),
} satisfies Meta<typeof CommitMessage>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Merge: Story = {
	play: async ({ canvas }) => {
		await expect(
			canvas.getByRole("img", { name: "Merge commit" }),
		).toBeVisible();
		const message = canvas.getByTitle(mergeRow.commit.message);
		await expect(message.innerText).toBe(mergeRow.commit.message);
		await expectFits(message);
	},
};

export const Empty: Story = {
	args: {
		row: {
			...mergeRow,
			isMergeCommit: false,
			commit: { ...mergeRow.commit, message: "" },
		},
	},
	play: async ({ canvas }) => {
		await expect(canvas.getByText("(no commit message)")).toBeVisible();
		await expect(canvas.queryByLabelText("Merge commit")).toBeNull();
	},
};
