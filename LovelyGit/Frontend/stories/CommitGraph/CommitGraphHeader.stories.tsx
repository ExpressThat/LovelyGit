import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { CommitGraphHeader } from "@/components/CommitGraph/components/CommitGraphHeader";
import { COL_MIN, COL_ORDER } from "@/components/CommitGraph/constants";
import { expectFocused } from "../checks";

const meta = {
	title: "Commit graph/CommitGraphHeader",
	component: CommitGraphHeader,
	parameters: {
		docs: {
			description: {
				component:
					"Uses the same column sizes as the history rows. Tab through four dividers from left to right. Arrow keys resize adjacent columns, Home and End reach the limits and Enter resets the layout. Loading replaces the subject heading while the first page arrives.",
			},
		},
	},
	args: {
		isInitialLoading: false,
		widths: COL_MIN,
		templateColumns: COL_ORDER.map((key) => `${COL_MIN[key]}px`).join(" "),
		onResizeStart: fn(),
		onResizeBy: fn(),
		onReset: fn(),
	},
} satisfies Meta<typeof CommitGraphHeader>;
export default meta;
type Story = StoryObj<typeof meta>;

export const MinimumWidths: Story = {
	play: async ({ canvas, userEvent }) => {
		const first = canvas.getByRole("button", { name: "Resize Branch column" });
		first.focus();
		await userEvent.tab();
		await expectFocused(
			canvas.getByRole("button", { name: "Resize Graph column" }),
		);
		await expect(canvas.getAllByRole("button")).toHaveLength(4);
		await expect(
			canvas.queryByRole("button", { name: "Resize Author column" }),
		).toBeNull();
	},
};

export const Loading: Story = {
	args: { isInitialLoading: true },
	play: async ({ canvas }) => {
		await expect(canvas.getByText("Loading")).toBeVisible();
	},
};
