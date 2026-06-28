import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { CommitDetailsCopyButtons } from "@/components/CommitDetails/CommitDetailsCopyButtons";
import { commit } from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitDetailsCopyButtons",
	component: CommitDetailsCopyButtons,
	parameters: {
		docs: {
			description: {
				component:
					"Separates copying a full hash, abbreviated hash, subject or complete message. Blank fields have no copy action.",
			},
		},
	},
	args: { details: commit },
} satisfies Meta<typeof CommitDetailsCopyButtons>;
export default meta;
type Story = StoryObj<typeof meta>;

export const AllFields: Story = {
	play: async ({ canvas }) => {
		for (const label of [
			"Copy full hash",
			"Copy short hash",
			"Copy subject",
			"Copy message",
		]) {
			await expect(canvas.getByRole("button", { name: label })).toBeEnabled();
		}
	},
};
export const BlankMessage: Story = {
	args: { details: { ...commit, subject: "", message: "", body: "" } },
	play: async ({ canvas }) => {
		await expect(
			canvas.queryByRole("button", { name: "Copy subject" }),
		).not.toBeInTheDocument();
		await expect(
			canvas.getByRole("button", { name: "Copy full hash" }),
		).toBeEnabled();
	},
};
