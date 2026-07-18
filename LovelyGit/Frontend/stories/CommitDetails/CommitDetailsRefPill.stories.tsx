import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { CommitDetailsRefPill } from "@/components/CommitDetails/CommitDetailsRefPill";
import {refs} from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitDetailsRefPill",
	component: CommitDetailsRefPill,
	parameters: {docs:{description:{component:"Shows one branch or tag."}}},
	args: { refItem:refs[0] },
} satisfies Meta<typeof CommitDetailsRefPill>;
export default meta;

export const Example:StoryObj<typeof meta> = {
	play: async ({canvas}) => {
		await expect(canvas.getByTitle("main")).toBeVisible();
	},
};
