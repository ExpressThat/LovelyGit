import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, within } from "storybook/test";
import { CommitDetailsRefs } from "@/components/CommitDetails/CommitDetailsRefs";
import { expectFullyVisible } from "../checks";
import { refs } from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitDetailsRefs",
	component: CommitDetailsRefs,
	parameters: {
		docs: {
			description: {
				component:
					"Previews references and lets users expand and filter the full list. Clearing a search restores the results without changing the commit.",
			},
		},
	},
	args: { refs },
} satisfies Meta<typeof CommitDetailsRefs>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Filter: Story = {
	play: async ({ canvas, userEvent }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: "Show all 32 references" }),
		);
		const input = await canvas.findByRole("textbox", {
			name: "Filter commit references",
		});
		await expectFullyVisible(input);
		await userEvent.type(input, "absent");
		await expect(
			canvas.getByText("No references match this filter."),
		).toBeVisible();
		await userEvent.clear(input);
		await userEvent.type(input, "release-31");
		const list = canvas.getByRole("list", { name: "All references" });
		await expectFullyVisible(
			within(list).getByRole("img", { name: "Tag: release-31" }),
		);
	},
};
