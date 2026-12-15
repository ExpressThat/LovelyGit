import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, within } from "storybook/test";
import { PatchFileList } from "@/components/TopNavBar/components/PatchFileList";
import { patchPreview } from "../../.storybook/patchFixture";
import { expectFits, expectFocused } from "../checks";

const meta = {
	title: "Toolbar/PatchFileList",
	component: PatchFileList,
	args: { files: patchPreview.files },
	parameters: {
		docs: {
			description: {
				component:
					"Read-only list of paths and line counts. Reverse swaps additions and deletions. Lists over 30 files render a window of rows. The text is selectable and has no action buttons.",
			},
		},
	},
} satisfies Meta<typeof PatchFileList>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Small: Story = {
	play: async ({ canvas }) => {
		await expect(canvas.getByText("docs/shortcuts.md")).toBeVisible();
		await expectFits(canvas.getByRole("list"));
	},
};
export const LargeInverse: Story = {
	args: {
		reverse: true,
		files: Array.from({ length: 5000 }, (_, i) => ({
			path: `docs/page-${i}.md`,
			additions: i + 1,
			deletions: i,
		})),
	},
	play: async ({ canvas, userEvent }) => {
		await userEvent.tab();
		await expectFocused(canvas.getByRole("region", { name: "Changed files" }));
		const rows = canvas.getAllByRole("listitem");
		await expect(rows.length).toBeLessThan(50);
		await expect(within(rows[0]).getByText("−1")).toBeVisible();
		await expect(within(rows[0]).getByText("+0")).toBeVisible();
	},
};
