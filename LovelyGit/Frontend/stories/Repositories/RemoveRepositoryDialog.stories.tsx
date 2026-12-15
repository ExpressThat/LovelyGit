import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor, within } from "storybook/test";
import { RemoveRepositoryDialog } from "@/components/RemoveRepositoryDialog";
import { getCommitDraft } from "@/lib/commitDrafts";
import { sampleRepository } from "../../.storybook/fixtureBridge";
import { expectFits, expectFocused, expectFullyVisible } from "../checks";
import { unsentDraft } from "../fixtures/unsentDraft";

const meta = {
	title: "Repositories/RemoveRepositoryDialog",
	component: RemoveRepositoryDialog,
	args: {
		repository: sampleRepository,
		onClose: fn(),
		onRemove: fn(async () => {}),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Confirms removal of a saved path. Keep repository receives focus. Escape cancels and returns focus to the supplied trigger. Removing an unsent draft requires explicit discard and passes the reviewed draft to onRemove. A failed removal stays open for retry.",
			},
		},
	},
} satisfies Meta<typeof RemoveRepositoryDialog>;
export default meta;
type Story = StoryObj<typeof meta>;
export const WarnBeforeDiscard: Story = {
	beforeEach: () => unsentDraft(),
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		const dialog = await body.findByRole("alertdialog", {
			name: /Remove Harbor/,
		});
		await expect(dialog).toHaveAccessibleDescription(/unsent commit/);
		await expect(dialog).not.toHaveTextContent("Check tide marks");
		await expectFullyVisible(dialog);
		await expectFits(dialog);
		await expectFocused(body.getByRole("button", { name: "Keep repository" }));
		await userEvent.tab();
		const action = body.getByRole("button", { name: /Discard draft/ });
		await expectFocused(action);
		const keep = body.getByRole("button", { name: "Keep repository" });
		await expect(keep.getBoundingClientRect().bottom).toBeLessThanOrEqual(
			action.getBoundingClientRect().top,
		);
		await userEvent.keyboard("{Escape}");
		await expect(args.onClose).toHaveBeenCalledOnce();
		await expect(args.onRemove).not.toHaveBeenCalled();
		await expect(getCommitDraft(sampleRepository.id).normal.title).toBe(
			"Check tide marks",
		);
	},
};

export const Retry: Story = {
	globals: { theme: "Midnight" },
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		args.onRemove.mockRejectedValueOnce(new Error("Database busy"));
		const button = await body.findByRole("button", {
			name: "Remove from LovelyGit",
		});
		await userEvent.click(button);
		await expect(await body.findByRole("alert")).toHaveTextContent(
			"Database busy",
		);
		await expect(args.onClose).not.toHaveBeenCalled();
		await expect(button).toBeEnabled();
		await userEvent.click(button);
		await waitFor(() => expect(args.onClose).toHaveBeenCalledOnce());
		await expect(body.queryByRole("alert")).not.toBeInTheDocument();
	},
};
