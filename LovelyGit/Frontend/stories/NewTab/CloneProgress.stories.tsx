import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { CloneProgress } from "@/components/NewTab/CloneProgress";

const progress = {
	operationId: "demo",
	stage: "Receiving objects",
	message: "Receiving objects: 42 of 60",
	percent: 48,
	phasePercent: 70,
};

const meta = {
	title: "Repositories/CloneProgress",
	component: CloneProgress,
	args: { progress },
	parameters: {
		docs: {
			description: {
				component:
					"Reports overall and phase progress independently. A null percentage indicates that Git has not reported a total yet. Each progress bar exposes its own accessible name.",
			},
		},
	},
} satisfies Meta<typeof CloneProgress>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Receiving: Story = {
	play: async ({ canvas }) => {
		await expect(canvas.getByRole("status")).toHaveTextContent(
			"Receiving objects",
		);
		await expect(
			canvas.getByRole("progressbar", { name: "Overall progress" }),
		).toHaveAttribute("aria-valuenow", "48");
		await expect(
			canvas.getByRole("progressbar", {
				name: "Current phase: Receiving objects",
			}),
		).toHaveAttribute("aria-valuenow", "70");
	},
};

export const Waiting: Story = {
	args: {
		progress: {
			...progress,
			stage: "Connecting",
			message: "Waiting for remote",
			percent: null,
			phasePercent: null,
		},
	},
	play: async ({ canvas }) => {
		const bars = canvas.getAllByRole("progressbar");
		await expect(bars).toHaveLength(2);
		for (const bar of bars)
			await expect(bar).not.toHaveAttribute("aria-valuenow");
	},
};

export const Finished: Story = {
	args: {
		progress: {
			...progress,
			stage: "Complete",
			message: "Checkout complete",
			percent: 100,
			phasePercent: 100,
		},
	},
	play: async ({ canvas }) => {
		await expect(canvas.getByRole("status")).toHaveTextContent(
			"Checkout complete",
		);
		await expect(
			canvas.getByRole("progressbar", { name: "Overall progress" }),
		).toHaveAttribute("aria-valuenow", "100");
	},
};
