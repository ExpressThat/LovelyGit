import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor } from "storybook/test";
import { VirtualCommitChangedFilesList } from "@/components/CommitDetails/VirtualCommitChangedFilesList";
import { commit } from "../fixtures/commit";

const meta = {
	title: "Commit details/VirtualCommitChangedFilesList",
	component: VirtualCommitChangedFilesList,
	parameters: {
		docs: {
			description: {
				component:
					"Renders a bounded window of files. Keyboard navigation reaches a distant file without mounting every row.",
			},
		},
	},
	args: {
		files: Array.from({ length: 100 }, (_, index) => ({
			...commit.changedFiles[0],
			path: `file-${index}.ts`,
		})),
		hasLineStats: true,
		onOpenHistory: fn(),
		onOpenBlame: fn(),
		onSelectFile: fn(),
	},
} satisfies Meta<typeof VirtualCommitChangedFilesList>;
export default meta;
type Story = StoryObj<typeof meta>;

export const LargeCommit: Story = {
	play: async ({ canvas, userEvent }) => {
		const first = canvas.getByRole("button", { name: /file-0.ts/ });
		await expect(canvas.getAllByRole("listitem").length).toBeLessThan(100);
		first.focus();
		await userEvent.keyboard("{End}");
		const last = await canvas.findByRole("button", { name: /file-99.ts/ });
		await waitFor(async () => {
			await expect(last).toHaveFocus();
		});
	},
};
