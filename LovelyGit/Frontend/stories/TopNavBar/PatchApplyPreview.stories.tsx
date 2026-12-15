import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { PatchApplyPreview } from "@/components/TopNavBar/components/PatchApplyPreview";
import { patchPreview } from "../../.storybook/patchFixture";
import { expectFits, expectFocused } from "../checks";

const meta = {
	title: "Toolbar/PatchApplyPreview",
	component: PatchApplyPreview,
	args: {
		preview: patchPreview,
		reverse: false,
		stageChanges: false,
		disabled: false,
		onReverseChange: fn(),
		onStageChangesChange: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Totals and per-file counts reflect the selected direction. Stage includes the index. A limited preview identifies the number of files shown. Use Tab and Space to operate the two options.",
			},
		},
	},
	render: (args) => (
		<div className="w-72 space-y-3">
			<PatchApplyPreview {...args} />
		</div>
	),
} satisfies Meta<typeof PatchApplyPreview>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Forward: Story = {
	play: async ({ canvas, userEvent, args }) => {
		await expect(canvas.getAllByText("+3")).toHaveLength(2);
		await userEvent.tab();
		await expectFocused(
			canvas.getByRole("checkbox", { name: "Stage applied changes" }),
		);
		await userEvent.keyboard(" ");
		await expect(args.onStageChangesChange).toHaveBeenCalledWith(true);
	},
};
export const Reverse: Story = {
	args: { reverse: true, preview: { ...patchPreview, isTruncated: true } },
	globals: { theme: "Midnight" },
	play: async ({ canvas }) => {
		await expect(canvas.getAllByText("−3")).toHaveLength(2);
		await expect(canvas.getByText(/Preview limited/)).toBeVisible();
		await expectFits(canvas.getByRole("list"));
	},
};
