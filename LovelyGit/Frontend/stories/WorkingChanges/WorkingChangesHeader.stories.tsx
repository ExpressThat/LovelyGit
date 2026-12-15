import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { WorkingChangesHeader } from "@/components/WorkingChanges/WorkingChangesPanelParts";
import { expectFits, expectFocused } from "../checks";

const meta = {
	title: "Working changes/WorkingChangesHeader",
	component: WorkingChangesHeader,
	parameters: {
		docs: {
			description: {
				component:
					"Announces the change count as a polite status. A partially staged file contributes one staged change and one unstaged change. Tab to Refresh working changes and press Enter to update the list. The parent supplies the total across pages and handles refresh errors. The refresh button is unavailable during a scan. When discovery is incomplete the count can still grow.",
			},
		},
	},
	args: { isLoading: false, onRefresh: fn(), totalCount: 1 },
} satisfies Meta<typeof WorkingChangesHeader>;
export default meta;
type Story = StoryObj<typeof meta>;

export const OneChange: Story = {
	play: async ({ canvas, userEvent, args }) => {
		await expect(canvas.getByRole("status")).toHaveTextContent(/^1 change$/);
		const refresh = canvas.getByRole("button", {
			name: "Refresh working changes",
		});
		await userEvent.tab();
		await expectFocused(refresh);
		await userEvent.keyboard("{Enter}");
		await expect(args.onRefresh).toHaveBeenCalledTimes(1);
	},
};

export const Scanning: Story = {
	globals: { theme: "Midnight" },
	args: { isLoading: true, isStatusComplete: false, totalCount: 3 },
	play: async ({ canvas, args }) => {
		const refresh = canvas.getByRole("button", {
			name: "Refresh working changes",
		});
		await expect(refresh).toBeDisabled();
		await expect(canvas.getByText("Finding untracked files…")).toBeVisible();
		await expect(canvas.getByRole("status")).toHaveTextContent(/^3 changes$/);
		await expect(args.onRefresh).not.toHaveBeenCalled();
	},
};

export const Clean: Story = {
	args: { totalCount: 0 },
	decorators: [
		(Story) => (
			<div className="w-56 max-w-full">
				<Story />
			</div>
		),
	],
	play: async ({ canvas }) => {
		const status = canvas.getByRole("status");
		await expect(status).toHaveTextContent(/^0 changes$/);
		await expectFits(status);
		await expect(
			canvas.getByRole("button", { name: "Refresh working changes" }),
		).toBeEnabled();
	},
};
