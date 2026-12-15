import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { CompactDiffContent } from "@/components/CommitFileDiff/CompactDiffContent";
import { compact } from "../../.storybook/diffFixture";
import { expectFocused } from "../checks";

const meta = {
	title: "Working changes/CompactDiffContent",
	component: CompactDiffContent,
	args: {
		contextLines: 3,
		diff: compact,
		isLineActionBusy: false,
		lineDisplayMode: "Changes",
		onStageLine: fn(),
		onStageHunk: fn(),
		wrapLines: false,
	},
	decorators: [
		(Story) => (
			<div className="flex h-[360px] flex-col">
				<Story />
			</div>
		),
	],
	parameters: {
		docs: {
			description: {
				component:
					"Decodes compressed diff rows in the selected layout. contextLines, lineDisplayMode and wrapLines control presentation. Tab to the line or hunk button and press Enter to request a change. The parent owns the current diff. Rows remain visible until Git confirms and the parent supplies the updated payload.",
			},
		},
	},
} satisfies Meta<typeof CompactDiffContent>;
export default meta;
type Story = StoryObj<typeof meta>;
const name = "Stage addition at line 1";
export const RequestStage: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const button = await canvas.findByRole("button", { name });
		button.focus();
		await userEvent.keyboard("{Enter}");
		await expect(args.onStageLine).toHaveBeenCalledOnce();
		await expectFocused(button);
		await expect(canvas.getByRole("button", { name })).toBeInTheDocument();
	},
};
export const Busy: Story = {
	args: { isLineActionBusy: true },
	play: async ({ canvas }) => {
		await expect(await canvas.findByRole("button", { name })).toBeDisabled();
		await expect(
			canvas.getByRole("button", { name: /Stage hunk starting/ }),
		).toBeDisabled();
	},
};
export const DecodeError: Story = {
	args: { diff: { ...compact, compactLineSchema: "unsupported" } },
	play: async ({ canvas }) => {
		await expect(await canvas.findByRole("alert")).toHaveTextContent(
			"Unsupported compact diff schema",
		);
	},
};
