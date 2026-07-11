import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { CommitParentSelector } from "@/components/CommitDetails/CommitParentSelector";


const meta = {
	title: "Commit details/CommitParentSelector",
	component: CommitParentSelector,
	parameters: {docs:{description:{component:"Chooses a parent for a merge comparison."}}},
	args: { parents:["a".repeat(40),"b".repeat(40)], selectedIndex:0,busy:false,onChange:fn() },
} satisfies Meta<typeof CommitParentSelector>;
export default meta;

export const Example:StoryObj<typeof meta> = {
	play: async ({canvas}) => {
		await expect(canvas.getAllByRole("button")[0]).toHaveAttribute("aria-pressed","true");
	},
};
