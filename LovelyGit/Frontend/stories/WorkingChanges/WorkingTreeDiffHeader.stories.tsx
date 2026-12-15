import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { WorkingTreeDiffHeader } from "@/components/WorkingChanges/WorkingTreeDiffHeader";
import { file } from "@/test/workingDiff";
import { expectFocused, expectPointerTarget } from "../checks";

const meta = {
	title: "Working changes/WorkingTreeDiffHeader",
	component: WorkingTreeDiffHeader,
	args: {
		file: file({ group: "Unstaged", path: "harbor/piers.txt" }),
		onClose: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Shows the comparison path and original name for a rename. Tab to Close diff and press Enter to return. Binary comparisons hide the text toolbar. Set complete when staging or unstaging finishes the comparison so the old group and status no longer appear.",
			},
		},
	},
} satisfies Meta<typeof WorkingTreeDiffHeader>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Review: Story = {
	play: async ({ canvas, userEvent, args }) => {
		await expect(
			canvas.getByRole("toolbar", { name: "Diff display controls" }),
		).toBeVisible();
		const close = canvas.getByRole("button", { name: "Close diff" });
		await userEvent.tab();
		await expectFocused(close);
		await userEvent.keyboard("{Enter}");
		await expect(args.onClose).toHaveBeenCalledOnce();
	},
};
export const Complete: Story = {
	args: { complete: true },
	globals: { theme: "Midnight" },
	play: async ({ canvas }) => {
		await expect(canvas.getByTitle("harbor/piers.txt")).toBeVisible();
		await expect(canvas.queryByRole("toolbar")).toBeNull();
		await expect(canvas.queryByText("Unstaged")).toBeNull();
		await expectPointerTarget(
			canvas.getByRole("button", { name: "Close diff" }),
		);
	},
};
export const BinaryRename: Story = {
	args: {
		file: file({
			path: "assets/pier.png",
			oldPath: "old/jetty.png",
			status: "Renamed",
			isBinary: true,
		}),
	},
	play: async ({ canvas }) => {
		await expect(
			canvas.getByTitle("old/jetty.png → assets/pier.png"),
		).toBeVisible();
		await expect(canvas.queryByRole("toolbar")).toBeNull();
	},
};
