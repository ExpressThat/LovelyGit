import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { CommitDetailsRefList } from "@/components/CommitDetails/CommitDetailsRefList";
import {refs} from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitDetailsRefList",
	component: CommitDetailsRefList,
	parameters: {docs:{description:{component:"Displays a window of references."}}},
	args: { refs },
} satisfies Meta<typeof CommitDetailsRefList>;
export default meta;

export const Example:StoryObj<typeof meta> = {
	play: async ({canvas}) => {
		await expect(canvas.getByText("main")).toBeVisible();
	},
};
