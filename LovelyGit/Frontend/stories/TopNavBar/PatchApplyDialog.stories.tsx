import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { PatchApplyDialog } from "@/components/TopNavBar/components/PatchApplyDialog";
import { patchPreview } from "../../.storybook/patchFixture";
import { expectFits, expectFullyVisible } from "../checks";

const meta = {
	title: "Toolbar/PatchApplyDialog",
	component: PatchApplyDialog,
	args: {
		preview: patchPreview,
		isApplying: false,
		reverse: false,
		stageChanges: false,
		onOpenChange: fn(),
		onApply: fn(),
		onReverseChange: fn(),
		onStageChangesChange: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Review the file list and patch direction. A missing review prevents submission. A failure is announced in the dialog. Git owns the operation while applying, so Cancel, Close, Escape and the patch options cannot interrupt it.",
			},
		},
	},
} satisfies Meta<typeof PatchApplyDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Applying: Story = {
	args: { isApplying: true },
	globals: { theme: "Midnight" },
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		const dialog = await body.findByRole("dialog");
		await expectFullyVisible(dialog);
		await expectFullyVisible(body.getByText("docs/shortcuts.md"));
		await expect(
			body.getByRole("button", { name: "Checking and applying…" }),
		).toBeDisabled();
		await expect(body.getByRole("button", { name: "Cancel" })).toBeDisabled();
		await expect(body.queryByRole("button", { name: "Close" })).toBeNull();
		await userEvent.keyboard("{Escape}");
		await expect(args.onOpenChange).not.toHaveBeenCalled();
		await expect(dialog).toBeVisible();
	},
};
export const MissingReview: Story = {
	args: {
		preview: { ...patchPreview, reviewId: null },
		problem: "Choose this patch again before applying.",
	},
	play: async ({ canvasElement }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expect(await body.findByRole("alert")).toHaveTextContent(
			"Choose this patch again",
		);
		await expect(
			body.getByRole("button", { name: "Apply patch" }),
		).toBeDisabled();
		await expectFullyVisible(body.getByText("docs/shortcuts.md"));
		await expectFits(body.getByRole("dialog"));
	},
};
