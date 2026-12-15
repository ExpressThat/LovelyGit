import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor, within } from "storybook/test";
import { BisectControl } from "@/components/TopNavBar/components/BisectControl";
import { startBisectTrial } from "../../.storybook/bisectFixture";
import {
	expectFocused,
	expectFullyVisible,
	expectOverlayCleanup,
} from "../checks";

const meta = {
	title: "Top navigation/BisectControl",
	component: BisectControl,
	args: { repositoryId: "review", onRepositoryChanged: fn() },
	parameters: {
		docs: {
			description: {
				component:
					"Open Git bisect to verify the latest candidate before voting. If the checkout disappears, restore access and reload. A stale revision cannot advance or reset another session. Escape closes the panel without ending bisect.",
			},
		},
	},
} satisfies Meta<typeof BisectControl>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Unavailable: Story = {
	args: { repositoryId: null },
	play: async ({ canvas }) => {
		await expect(
			canvas.getByRole("button", { name: "Manage bisect" }),
		).toBeDisabled();
	},
};
export const ReviewAndReset: Story = {
	beforeEach: () => startBisectTrial("review"),
	play: async ({ canvas, canvasElement, args, userEvent }) => {
		const trigger = canvas.getByRole("button", { name: "Manage bisect" });
		await userEvent.click(trigger);
		const dialog = within(
			await within(canvasElement.ownerDocument.body).findByRole("dialog"),
		);
		await expectFullyVisible(await dialog.findByText("No checkout"));
		await userEvent.click(
			dialog.getByRole("button", { name: "Mark current revision good" }),
		);
		await expectFullyVisible(await dialog.findByText("First bad commit found"));
		await expect(dialog.getByText(/without switching branches/)).toBeVisible();
		await userEvent.click(
			dialog.getByRole("button", { name: "Reset bisect session" }),
		);
		await expectFullyVisible(
			await dialog.findByText("No active bisect session"),
		);
		await waitFor(() =>
			expect(args.onRepositoryChanged).toHaveBeenCalledTimes(2),
		);
		await userEvent.keyboard("{Escape}");
		await expectOverlayCleanup(canvasElement);
		await expectFocused(trigger);
	},
};
export const Retry: Story = {
	args: { repositoryId: "reconnect" },
	beforeEach: () => startBisectTrial("reconnect", { offline: true }),
	play: async ({ canvas, canvasElement, args, userEvent }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: "Manage bisect" }),
		);
		const dialog = within(
			await within(canvasElement.ownerDocument.body).findByRole("dialog"),
		);
		await expect(await dialog.findByRole("alert")).toHaveTextContent(
			"checkout is offline",
		);
		await expect(dialog.queryByRole("button", { name: /Reset/ })).toBeNull();
		await userEvent.click(
			dialog.getByRole("button", { name: "Reload bisect session" }),
		);
		await expectFullyVisible(await dialog.findByText("No checkout"));
		await expect(args.onRepositoryChanged).not.toHaveBeenCalled();
	},
};
