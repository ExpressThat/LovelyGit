import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { CommitDetailsHeader } from "@/components/CommitDetails/CommitDetailsHeader";
import {commit} from "../fixtures/commit";
import {createRef} from "react";

const meta = {
	title: "Commit details/CommitDetailsHeader",
	component: CommitDetailsHeader,
	parameters: {docs:{description:{component:"Summarizes author and subject."}}},
	args: { details:commit,headingRef:createRef<HTMLHeadingElement>() },
} satisfies Meta<typeof CommitDetailsHeader>;
export default meta;

export const Example:StoryObj<typeof meta> = {
	play: async ({canvas}) => {
		await expect(canvas.getByText(commit.subject)).toBeVisible();
	},
};
