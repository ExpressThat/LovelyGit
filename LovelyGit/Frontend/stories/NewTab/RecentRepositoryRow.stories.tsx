import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor, within } from "storybook/test";
import { RecentRepositoryRow } from "@/components/NewTab/RecentRepositoryRow";
import { getCommitDraft } from "@/lib/commitDrafts";
import { sampleRepository } from "../../.storybook/fixtureBridge";
import { expectOverlayCleanup } from "../checks";
import { unsentDraft } from "../fixtures/unsentDraft";

const meta = {
	title: "New tab/RecentRepositoryRow",
	component: RecentRepositoryRow,

	args: {
		repository: sampleRepository,
		onOpen: fn(),
		onRemove: fn(async () => {}),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Open a saved repository with Enter. The context menu offers removal from the list. Canceling the confirmation keeps the folder registered and preserves any unsent draft.",
			},
		},
	},
} satisfies Meta<typeof RecentRepositoryRow>;
export default meta;
type Story = StoryObj<typeof meta>;

export const OpenByKeyboard: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const row = canvas.getByRole("button", { name: /Harbor/ });
		row.focus();
		await userEvent.keyboard("{Enter}");
		await expect(args.onOpen).toHaveBeenCalledTimes(1);
		await expect(args.onRemove).not.toHaveBeenCalled();
	},
};
export const KeepEntry: Story = {
	render: (args) => (
		<>
			<button type="button">Another action</button>
			<RecentRepositoryRow {...args} />
		</>
	),
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		const row = canvas.getByRole("button", { name: /Harbor/ });
		await userEvent.click(
			canvas.getByRole("button", { name: "Another action" }),
		);
		await userEvent.pointer({ target: row, keys: "[MouseRight]" });
		await userEvent.click(
			await body.findByRole("menuitem", { name: /Remove from LovelyGit/ }),
		);
		const dialog = await body.findByRole("alertdialog", {
			name: /Remove Harbor/,
		});
		await expect(dialog).toHaveTextContent("Files on disk are not changed");
		await userEvent.click(
			within(dialog).getByRole("button", { name: "Keep repository" }),
		);
		await waitFor(() =>
			expect(body.queryByRole("alertdialog")).not.toBeInTheDocument(),
		);
		await expectOverlayCleanup(canvasElement);
		await expect(row).toBeVisible();
		await waitFor(() => expect(row).toHaveFocus());
		await expect(args.onRemove).not.toHaveBeenCalled();
		await expect(args.onOpen).not.toHaveBeenCalled();
	},
};
export const ReviewDraft: Story = {
	beforeEach: () => unsentDraft(),
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		const row = await canvas.findByRole("button", { name: /Harbor/ });
		const body = within(canvasElement.ownerDocument.body);
		await userEvent.pointer({ target: row, keys: "[MouseRight]" });
		await userEvent.click(
			await body.findByRole("menuitem", { name: /Remove from LovelyGit/ }),
		);
		const dialog = await body.findByRole("alertdialog");
		await expect(dialog).toHaveAccessibleDescription(/unsent commit/);
		await userEvent.keyboard("{Escape}");
		await waitFor(() =>
			expect(body.queryByRole("alertdialog")).not.toBeInTheDocument(),
		);
		await expectOverlayCleanup(canvasElement);
		await expect(args.onRemove).not.toHaveBeenCalled();
		await expect(getCommitDraft(sampleRepository.id).normal.title).toBe(
			"Check tide marks",
		);
	},
};
