import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { CommitChangedFileStats } from "@/components/CommitDetails/CommitChangedFileStats";
import {commit} from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitChangedFileStats",
	component: CommitChangedFileStats,
	parameters: {docs:{description:{component:"Shows per-file totals."}}},
	args: { file:commit.changedFiles[0],visible:true },
} satisfies Meta<typeof CommitChangedFileStats>;
export default meta;

export const Example:StoryObj<typeof meta> = {
	play: async ({canvas}) => {
		await expect(canvas.getByText("+12")).toBeVisible();
	},
};
