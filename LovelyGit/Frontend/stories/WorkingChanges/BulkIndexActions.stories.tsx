import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { BulkIndexActions } from "@/components/WorkingChanges/WorkingChangesPanelParts";
import { expectFits, expectFocused } from "../checks";

const meta = {
	title: "Working changes/BulkIndexActions",
	component: BulkIndexActions,
	parameters: {
		docs: {
			description: {
				component:
					"Stage and unstage actions are independently available. Busy operations lock both controls. Tab skips disabled actions and Enter invokes the focused action. These stories use in-memory callbacks.",
			},
		},
	},
	args: {
		canStage: true,
		canUnstage: true,
		isBusy: false,
		onStageAll: fn(),
		onUnstageAll: fn(),
	},
} satisfies Meta<typeof BulkIndexActions>;
export default meta;
type Story = StoryObj<typeof meta>;

export const BothAvailable: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const stage = canvas.getByRole("button", { name: "Stage all" });
		await expectFits(stage);
		await userEvent.tab();
		await expectFocused(stage);
		await userEvent.tab();
		await expectFocused(canvas.getByRole("button", { name: "Unstage all" }));
		await userEvent.tab({ shift: true });
		await expectFocused(stage);
		await userEvent.keyboard("{Enter}");
		await expect(args.onStageAll).toHaveBeenCalledTimes(1);
		await expect(args.onUnstageAll).not.toHaveBeenCalled();
	},
};

export const StagedOnly: Story = {
	args: { canStage: false },
	globals: { theme: "Midnight" },
	play: async ({ canvas, userEvent, args }) => {
		await expect(
			canvas.getByRole("button", { name: "Stage all" }),
		).toBeDisabled();
		await userEvent.tab();
		await expectFocused(canvas.getByRole("button", { name: "Unstage all" }));
		await userEvent.keyboard("{Enter}");
		await expect(args.onUnstageAll).toHaveBeenCalledTimes(1);
		await expect(args.onStageAll).not.toHaveBeenCalled();
	},
};

export const Busy: Story = {
	args: { isBusy: true },
	play: async ({ canvas }) => {
		await expect(
			canvas.getByRole("button", { name: "Stage all" }),
		).toBeDisabled();
		await expect(
			canvas.getByRole("button", { name: "Unstage all" }),
		).toBeDisabled();
	},
};
