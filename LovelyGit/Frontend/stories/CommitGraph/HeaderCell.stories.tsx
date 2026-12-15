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
					"Identifies a graph column and optionally provides a resize handle. Drag or press the arrow keys to move the divider. Shift adjusts one pixel at a time. Home and End reach the limits. Enter, Space and double-click restore automatic sizing.",
			},
		},
	},
	args: {
		keyName: "author",
		label: "Author",
		onResizeStart: fn(),
		onResizeBy: fn(),
		onReset: fn(),
		width: 160,
		showHandle: true,
	},
} satisfies Meta<typeof HeaderCell>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Resizable: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const handle = canvas.getByRole("button", { name: "Resize Author column" });
		await userEvent.click(handle);
		handle.focus();
		await userEvent.keyboard("{ArrowLeft}{Shift>}{ArrowRight}{/Shift}{Enter}");
		await expect(args.onResizeBy).toHaveBeenNthCalledWith(1, "author", -12);
		await expect(args.onResizeBy).toHaveBeenNthCalledWith(2, "author", 1);
		await expect(args.onReset).toHaveBeenCalledTimes(1);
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
