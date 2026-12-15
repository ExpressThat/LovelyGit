import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { StashInspectionFileList } from "@/components/WorkingChanges/StashInspectionFileList";
import type { StashInspectionFile } from "@/components/WorkingChanges/useStashInspection";
import { commit } from "../fixtures/commit";

const files: StashInspectionFile[] = [
	{ commitHash: commit.hash, source: "Tracked", file: commit.changedFiles[0] },
	{
		commitHash: "d".repeat(40),
		source: "Untracked",
		file: {
			...commit.changedFiles[1],
			path: "images/banner.png",
			isBinary: true,
		},
	},
];
const meta = {
	title: "Working changes/StashInspectionFileList",
	component: StashInspectionFileList,
	args: { files, selected: files[0], onSelect: fn() },
	parameters: {
		docs: {
			description: {
				component:
					"Read the source and status beside each stashed path. Line counts are announced by name. Binary files have a label in place of line counts. Selecting a file opens a read-only diff from its own stash parent.",
			},
		},
	},
} satisfies Meta<typeof StashInspectionFileList>;
export default meta;
type Story = StoryObj<typeof meta>;
export const TrackedAndUntracked: Story = {
	play: async ({ canvas, args, userEvent }) => {
		await expect(
			canvas.getByRole("button", { name: /12 additions, 3 deletions/ }),
		).toHaveAttribute("aria-current", "true");
		await userEvent.click(canvas.getByRole("button", { name: /Binary/ }));
		await expect(args.onSelect).toHaveBeenCalledWith(files[1]);
	},
};
