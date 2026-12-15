import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { DiscardWorkingTreeChangesDialog } from "@/components/WorkingChanges/DiscardWorkingTreeChangesDialog";
import { expectFocused, expectFullyVisible } from "../checks";
import { workingPanel } from "../fixtures/workingPanel";

const file = workingPanel().changes.staged[0];
const meta = {
	title: "Working changes/DiscardWorkingTreeChangesDialog",
	component: DiscardWorkingTreeChangesDialog,
	args: {
		files: [
			{ ...file, group: "Unstaged", path: "report[1].txt" },
			{ ...file, group: "Untracked", status: "Added", path: "notes.txt" },
		],
		isDiscarding: false,
		isOpen: true,
		onConfirm: fn(),
		onOpenChange: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Review exactly which tracked edits will be restored and which untracked files will be deleted. Cancel stays available while LovelyGit checks their contents. A failed check blocks confirmation. The desktop app checks again before writing.",
			},
		},
	},
} satisfies Meta<typeof DiscardWorkingTreeChangesDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Checking: Story = {
	args: { isReviewing: true },
	play: async ({ canvasElement }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("alertdialog"));
		await expect(body.getByRole("status")).toHaveTextContent(
			"Checking the selected files",
		);
		await expect(
			body.getByRole("button", { name: "Discard changes" }),
		).toBeDisabled();
		await expectFocused(body.getByRole("button", { name: "Cancel" }));
	},
};

export const Unavailable: Story = {
	args: { reviewError: "The repository folder is unavailable." },
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("alertdialog"));
		await expect(body.getByRole("alert")).toHaveTextContent(
			"Cancel and refresh",
		);
		await expect(
			body.getByRole("button", { name: "Discard changes" }),
		).toBeDisabled();
		await userEvent.keyboard("{Escape}");
		await expect(args.onOpenChange).toHaveBeenCalledWith(
			false,
			expect.anything(),
		);
		await expect(args.onConfirm).not.toHaveBeenCalled();
	},
};

export const MixedSelection: Story = {
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("alertdialog"));
		await expect(body.getAllByRole("listitem")).toHaveLength(2);
		await expect(body.getByText("report[1].txt")).toBeVisible();
		await userEvent.click(
			body.getByRole("button", { name: "Discard changes" }),
		);
		await expect(args.onConfirm).toHaveBeenCalledOnce();
	},
};
