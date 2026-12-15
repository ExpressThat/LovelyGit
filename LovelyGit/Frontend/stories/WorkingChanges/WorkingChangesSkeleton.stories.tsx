import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { WorkingChangesSkeleton } from "@/components/WorkingChanges/WorkingChangesPanelParts";
import { expectFits } from "../checks";

const meta = {
	title: "Working changes/WorkingChangesSkeleton",
	component: WorkingChangesSkeleton,
	parameters: {
		docs: {
			description: {
				component:
					"A noninteractive loading placeholder. A live status identifies the pending view for assistive technology. The pulse switches off when reduced motion is requested.",
			},
		},
	},
} satisfies Meta<typeof WorkingChangesSkeleton>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Loading: Story = {
	play: async ({ canvas }) => {
		const status = canvas.getByRole("status");
		await expect(status).toHaveTextContent("Loading working changes…");
		await expectFits(status);
		await expect(canvas.queryByRole("button")).not.toBeInTheDocument();
	},
};
