import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { CommitDetailsChangedFilesList } from "@/components/CommitDetails/CommitDetailsChangedFilesList";
import {commit} from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitDetailsChangedFilesList",
	component: CommitDetailsChangedFilesList,
	parameters: {docs:{description:{component:"Shows file changes relative to the current parent."}}},
	args: { files:commit.changedFiles,hasLineStats:true,onOpenHistory:fn(),onOpenBlame:fn(),onSelectFile:fn() },
} satisfies Meta<typeof CommitDetailsChangedFilesList>;
export default meta;

export const Example:StoryObj<typeof meta> = {
	play: async ({canvas}) => {
		await expect(canvas.getByRole("button",{name:/Focus.tsx/})).toBeVisible();
	},
};
