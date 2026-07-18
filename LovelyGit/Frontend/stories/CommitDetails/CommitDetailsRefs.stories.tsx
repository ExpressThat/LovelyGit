import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { CommitDetailsRefs } from "@/components/CommitDetails/CommitDetailsRefs";
import {refs} from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitDetailsRefs",
	component: CommitDetailsRefs,
	parameters: {docs:{description:{component:"Previews the references pointing at a commit."}}},
	args: { refs },
} satisfies Meta<typeof CommitDetailsRefs>;
export default meta;

export const Example:StoryObj<typeof meta> = {
	play: async ({canvas}) => {
		await expect(canvas.getByText("main")).toBeVisible();
	},
};
