import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { HeaderCell } from "@/components/CommitGraph/components/HeaderCell";

const meta = {
	title: "Commit graph/HeaderCell",
	component: HeaderCell,
	parameters: {
		docs: {
			description: {
				component:
					"Identifies a graph column and optionally provides a resize handle. The handle passes the column key and pointer event back to the grid.",
			},
		},
	},
	args: {
		keyName: "author",
		label: "Author",
		onResizeStart: fn(),
		showHandle: true,
	},
} satisfies Meta<typeof HeaderCell>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Resizable: Story = {
	play: async ({ canvas, userEvent, args }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: "Resize Author column" }),
		);
		await expect(args.onResizeStart).toHaveBeenCalledTimes(1);
		await expect(args.onResizeStart.mock.calls[0][0]).toBe("author");
	},
};

export const Fixed: Story = {
	args: { showHandle: false },
	play: async ({ canvas }) => {
		await expect(canvas.getByText("Author")).toBeVisible();
		await expect(canvas.queryByRole("button")).not.toBeInTheDocument();
	},
};
