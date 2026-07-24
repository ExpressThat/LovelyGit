import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { VirtualCommitChangedFilesList } from "@/components/CommitDetails/VirtualCommitChangedFilesList";
import {commit} from "../fixtures/commit";

const meta = {
	title: "Commit details/VirtualCommitChangedFilesList",
	component: VirtualCommitChangedFilesList,
	parameters: {docs:{description:{component:"Shows file changes relative to the current parent."}}},
	args: { files:commit.changedFiles,hasLineStats:true,onOpenHistory:fn(),onOpenBlame:fn(),onSelectFile:fn() },
} satisfies Meta<typeof VirtualCommitChangedFilesList>;
export default meta;

export const Example:StoryObj<typeof meta> = {
	play: async ({canvas}) => {
		await expect(canvas.getByRole("button",{name:/Focus.tsx/})).toBeVisible();
	},
};
