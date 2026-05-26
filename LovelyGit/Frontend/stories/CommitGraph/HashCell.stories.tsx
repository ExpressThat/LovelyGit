import type { Meta, StoryObj } from "@storybook/react-vite";
import type { ComponentProps } from "react";
import { expect } from "storybook/test";
import { HashCell } from "@/components/CommitGraph/components/HashCell";

type Row = NonNullable<ComponentProps<typeof HashCell>["row"]>;

const meta = {
	title: "Commit graph/HashCell",
	component: HashCell,
	parameters: {
		docs: {
			description: {
				component:
					"Displays the first seven characters of a Git object ID. Keep the full hash in the row for operations.",
			},
		},
	},
	args: {
		row: {
			commit: { hash: "031fa27c90e64c45b05699793d047aa9a4f1d54f" },
		} as Row,
	},
} satisfies Meta<typeof HashCell>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Abbreviated: Story = {
	play: async ({ canvas }) => {
		await expect(canvas.getByText("031fa27")).toBeVisible();
	},
};

export const Loading: Story = {
	args: {row:null},
	play: async ({canvas}) => {
		await expect(canvas.queryByText("031fa27")).not.toBeInTheDocument();
	},
};
