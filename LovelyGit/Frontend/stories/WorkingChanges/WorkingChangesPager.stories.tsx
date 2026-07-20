import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { WorkingChangesPager } from "@/components/WorkingChanges/WorkingChangesPager";


const meta = {
	title: "Working changes/WorkingChangesPager",
	component: WorkingChangesPager,
	parameters: {docs:{description:{component:"Navigates between 250-file pages."}}},
	args: { offset:0, pageLength:250,totalCount:501,isBusy:false,onPageChange:fn() },
} satisfies Meta<typeof WorkingChangesPager>;
export default meta;

export const Example:StoryObj<typeof meta> = {
	play: async ({canvas}) => {
		await expect(canvas.getByRole("button",{name:"First file page"})).toBeDisabled();
	},
};
