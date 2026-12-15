import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { StashVirtualList } from "@/components/WorkingChanges/StashVirtualList";
import { recentWork, savedWork } from "../../.storybook/stashFixture";
import { expectFits, expectFocused } from "../checks";

const moved = { ...savedWork, selector: "stash@{1}" };
const meta = {
	title: "Working changes/StashVirtualList",
	component: StashVirtualList,
	args: {
		stashes: [recentWork, moved],
		busyAction: null,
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
					"Shows a window of saved entries. The applied set contains full commit IDs restored during this dialog session. Tab skips disabled restore actions. Press Enter on Inspect to review the files or Delete to request confirmation.",
			},
		},
	},
	render: (args) => (
		<div className="flex h-96 w-72 flex-col">
			<StashVirtualList {...args} applied={new Set([savedWork.commitHash])} />
		</div>
	),
} satisfies Meta<typeof StashVirtualList>;

export default meta;
type Story = StoryObj<typeof meta>;

export const MovedAfterPop: Story = {
	globals: { theme: "Midnight" },
	play: async ({ canvas, userEvent, args }) => {
		const region = canvas.getByRole("region", { name: "Saved stashes" });
		await expectFits(region);
		const row = within(canvas.getAllByRole("article")[1]);
		await expect(row.getByText("Already applied")).toBeVisible();
		for (const label of ["Apply", "Pop", "Branch from"]) {
			await expect(
				row.getByRole("button", { name: `${label} stash@{1}` }),
			).toBeDisabled();
			await expect(
				canvas.getByRole("button", { name: `${label} stash@{0}` }),
			).toBeEnabled();
		}
		await userEvent.click(
			row.getByRole("button", { name: "Inspect stash@{1}" }),
		);
		await expect(args.onInspect).toHaveBeenCalledWith(moved);
		await userEvent.tab();
		await expectFocused(row.getByRole("button", { name: "Delete stash@{1}" }));
		await userEvent.keyboard("{Enter}");
		await expect(args.onDrop).toHaveBeenCalledWith(moved);
		await expect(args.onApply).not.toHaveBeenCalled();
	},
};
