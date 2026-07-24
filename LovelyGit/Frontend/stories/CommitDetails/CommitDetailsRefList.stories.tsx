import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { CommitDetailsRefList } from "@/components/CommitDetails/CommitDetailsRefList";
import { refs } from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitDetailsRefList",
	component: CommitDetailsRefList,
	parameters: {
		docs: {
			description: {
				component:
					"Virtualizes long reference lists. Rows expose their position and the full list size. Focus the region for keyboard scrolling.",
			},
		},
	},
	args: { refs },
} satisfies Meta<typeof CommitDetailsRefList>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Keyboard: Story = {
	play: async ({ canvas, userEvent }) => {
		const region = canvas.getByRole("region", {
			name: "All references keyboard navigation",
		});
		await expect(canvas.getAllByRole("listitem")[0]).toHaveAttribute(
			"aria-setsize",
			"32",
		);
		region.focus();
		await userEvent.keyboard("{End}");
		await expect(
			await canvas.findByRole("img", { name: "Tag: release-31" }),
		).toBeVisible();
	},
};
