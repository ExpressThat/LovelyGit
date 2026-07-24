import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { CommitDetailsRefPill } from "@/components/CommitDetails/CommitDetailsRefPill";
import { refs } from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitDetailsRefPill",
	component: CommitDetailsRefPill,
	parameters: {
		docs: {
			description: {
				component:
					"Shows a Git reference with its type. Truncation keeps the full name available to assistive technology.",
			},
		},
	},
	args: { refItem: refs[0] },
} satisfies Meta<typeof CommitDetailsRefPill>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Local: Story = {
	play: async ({ canvas }) => {
		await expect(
			canvas.getByRole("img", { name: "Local branch: main" }),
		).toBeVisible();
	},
};
export const Tag: Story = {
	args: { refItem: refs[1] },
	play: async ({ canvas }) => {
		await expect(
			canvas.getByRole("img", { name: "Tag: release-1" }),
		).toBeVisible();
	},
};
