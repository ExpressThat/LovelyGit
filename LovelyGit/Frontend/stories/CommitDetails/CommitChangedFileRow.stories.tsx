import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { CommitChangedFileRow } from "@/components/CommitDetails/CommitChangedFileRow";
import {commit} from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitChangedFileRow",
	component: CommitChangedFileRow,
	parameters: {docs:{description:{component:"Selects a file to inspect."}}},
	args: { file:commit.changedFiles[0], index:0,hasLineStats:true,onOpenHistory:fn(),onOpenBlame:fn(),onSelectFile:fn() },
} satisfies Meta<typeof CommitChangedFileRow>;
export default meta;

export const Example:StoryObj<typeof meta> = {
	play: async ({canvas}) => {
		await expect(canvas.getByRole("button",{name:/Focus.tsx/})).toBeVisible();
	},
};
