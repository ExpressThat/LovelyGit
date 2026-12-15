import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor, within } from "storybook/test";
import { StartBisectDialog } from "@/components/CommitGraph/components/StartBisectDialog";
import { startBisectTrial } from "../../.storybook/bisectFixture";
import { expectFocused, expectFullyVisible } from "../checks";
import { mergeRow } from "../fixtures/graph";

const meta = {
	title: "Commit graph/StartBisectDialog",
	component: StartBisectDialog,
	args: {
		repositoryId: "start",
		commit: mergeRow,
		onOpenChange: fn(),
		onRepositoryChanged: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Review the known-good commit before marking HEAD bad. Starting can change the checked-out files. Cancel or press Escape to leave the repository alone. If Git refuses the checkout, resolve the reported issue before retrying.",
			},
		},
	},
} satisfies Meta<typeof StartBisectDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Confirm: Story = {
	beforeEach: () => startBisectTrial("start"),
	play: async ({ canvasElement, userEvent, args }) => {
		const dialog = await within(canvasElement.ownerDocument.body).findByRole(
			"alertdialog",
		);
		await expectFullyVisible(dialog);
		await expectFocused(within(dialog).getByRole("button", { name: "Cancel" }));
		await userEvent.keyboard("{Escape}");
		await expect(args.onOpenChange).toHaveBeenCalledWith(false);
		await expect(args.onRepositoryChanged).not.toHaveBeenCalled();
	},
};
export const NoRepository: Story = {
	args: { repositoryId: null },
	play: async ({ canvasElement }) => {
		const dialog = await within(canvasElement.ownerDocument.body).findByRole(
			"alertdialog",
		);
		await expectFullyVisible(dialog);
		await expect(
			within(dialog).getByRole("button", { name: "Start bisect" }),
		).toBeDisabled();
	},
};
export const Retry: Story = {
	args: { repositoryId: "blocked" },
	beforeEach: () => startBisectTrial("blocked", { blocked: true }),
	play: async ({ canvasElement, userEvent, args }) => {
		const dialog = await within(canvasElement.ownerDocument.body).findByRole(
			"alertdialog",
		);
		await expectFullyVisible(dialog);
		const start = within(dialog).getByRole("button", { name: "Start bisect" });
		await userEvent.click(start);
		await expect(await within(dialog).findByRole("alert")).toHaveTextContent(
			"Local changes would be overwritten",
		);
		await expect(args.onRepositoryChanged).not.toHaveBeenCalled();
		await waitFor(() => expect(start).toBeEnabled());
		await userEvent.click(start);
		await waitFor(() =>
			expect(args.onRepositoryChanged).toHaveBeenCalledOnce(),
		);
		await expect(args.onOpenChange).toHaveBeenCalledWith(false);
	},
};
