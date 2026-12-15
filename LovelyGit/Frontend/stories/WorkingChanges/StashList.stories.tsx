import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { StashList } from "@/components/WorkingChanges/StashList";
import { savedWork } from "../../.storybook/stashFixture";
import { expectFullyVisible } from "../checks";

const meta = {
	title: "Working changes/StashList",
	component: StashList,
	args: {
		stashes: [savedWork],
		busyAction: null,
		isLoading: false,
		loadError: null,
		onApply: fn(),
		onPop: fn(),
		onDrop: fn(),
		onInspect: fn(),
		onBranch: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"The newest stash is first. Verify the message and commit when numbers change. Apply keeps the stash, Pop removes it on success, and Branch restores it on a new branch. Inspect is read-only. Delete opens a confirmation. A recovery warning replaces stale entries. Git details expands with Enter or Space. After reload, the applied commit is marked by its hash even when the number changes.",
			},
		},
	},
	render: (args) => (
		<div className="grid h-80 w-full max-w-xl grid-rows-[minmax(0,1fr)]">
			<StashList {...args} />
		</div>
	),
} satisfies Meta<typeof StashList>;
export default meta;
type Story = StoryObj<typeof meta>;
export const Saved: Story = {
	play: async ({ args, canvas, userEvent }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: "Inspect stash@{0}" }),
		);
		await expect(args.onInspect).toHaveBeenCalledWith(savedWork);
		await expect(args.onApply).not.toHaveBeenCalled();
	},
};
export const Empty: Story = {
	args: { stashes: [] },
	play: async ({ canvas }) => {
		await expect(canvas.getByText("No saved stashes")).toBeVisible();
	},
};
export const Loading: Story = {
	args: { isLoading: true },
	play: async ({ canvas }) => {
		await expect(canvas.getByRole("status")).toHaveAccessibleName(
			"Loading stashes",
		);
		await expect(canvas.queryByRole("button")).toBeNull();
	},
};
export const Disconnected: Story = {
	args: { loadError: "Restore access to the checkout and reload." },
	play: async ({ canvas }) => {
		await expect(canvas.getByRole("alert")).toHaveTextContent("Restore access");
		await expect(canvas.queryByRole("button")).toBeNull();
	},
};
export const Busy: Story = {
	args: { busyAction: "Apply" },
	play: async ({ canvas }) => {
		for (const button of canvas.getAllByRole("button"))
			await expect(button).toBeDisabled();
	},
};

export const RecoveryAtNarrowWidth: Story = {
	render: (args) => (
		<div className="grid w-64">
			<StashList
				{...args}
				recovery={{
					hash: savedWork.commitHash,
					branch: `feature/${"x".repeat(60)}`,
					warning: "Could not lock refs/stash.",
				}}
			/>
		</div>
	),
	play: async ({ canvas, userEvent }) => {
		const warning = canvas.getByRole("alert");
		await expectFullyVisible(warning);
		await expect(warning).toHaveTextContent("Work restored");
		await expect(canvas.queryByRole("article")).toBeNull();
		await userEvent.tab();
		const details = canvas.getByRole("button", { name: "Git details" });
		await expect(details).toHaveFocus();
		await userEvent.keyboard("{Enter}");
		await expect(details).toHaveAttribute("aria-expanded", "true");
		await expect(canvas.getByText("Could not lock refs/stash.")).toBeVisible();
		await userEvent.keyboard(" ");
		await expect(details).toHaveAttribute("aria-expanded", "false");
		await expect(
			canvas.getByText("Could not lock refs/stash."),
		).not.toBeVisible();
		await expect(warning.scrollWidth).toBeLessThanOrEqual(warning.clientWidth);
	},
};
