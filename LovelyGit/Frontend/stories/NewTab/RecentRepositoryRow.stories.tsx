import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor, within } from "storybook/test";
import { RecentRepositoryRow } from "@/components/NewTab/RecentRepositoryRow";

import { sampleRepository } from "../../.storybook/fixtureBridge";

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
					"Open a saved repository with Enter. The context menu offers removal from the list. Canceling the confirmation keeps the folder registered.",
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
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		const row = canvas.getByRole("button", { name: /Harbor/ });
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
		await expect(row).toBeVisible();
		await expect(args.onRemove).not.toHaveBeenCalled();
		await expect(args.onOpen).not.toHaveBeenCalled();
	},
};
