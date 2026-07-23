import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { CommitDetailsMessage } from "@/components/CommitDetails/CommitDetailsMessage";
import {commit} from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitDetailsMessage",
	component: CommitDetailsMessage,
	parameters: {docs:{description:{component:"Shows the full commit body."}}},
	args: { message:commit.message },
} satisfies Meta<typeof CommitDetailsMessage>;
export default meta;

export const Example:StoryObj<typeof meta> = {
	play: async ({canvas}) => {
		await expect(canvas.getByText(commit.body)).toBeVisible();
	},
};
