import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { ChangedFileRow } from "@/components/WorkingChanges/WorkingChangedFileRow";
import { expectFocused, expectPointerTarget } from "../checks";

const meta = {
	title: "Working changes/ChangedFileRow",
	component: ChangedFileRow,
	parameters: {
		docs: {
			description: {
				component:
					"The file name opens its diff. Its accessible name includes status and line counts, so color carries no information on its own. The selection checkbox and single-file action are independent stops in the keyboard order. The action is unavailable during an index update.",
			},
		},
	},
	decorators: [
		(Story) => (
			<div className="max-w-lg bg-card text-card-foreground">
				<Story />
			</div>
		),
	],
	args: {
		file: {
			group: "Unstaged",
			path: "map.txt",
			oldPath: null,
			additions: 1,
			deletions: 1,
			isBinary: false,
			status: "Modified",
		},
		compact: true,
		rowActionLabel: "Stage",
		onAction: fn(),
		onToggleSelected: fn(),
		onOpenHistory: fn(),
		onOpenBlame: fn(),
		onSelect: fn(),
	},
} satisfies Meta<typeof ChangedFileRow>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Keyboard: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const row = canvas.getByRole("button", {
			name: "map.txt, Modified, 1 addition, 1 deletion",
		});
		const stage = canvas.getByRole("button", { name: "Stage map.txt" });
		await expectPointerTarget(stage);
		await userEvent.tab();
		await expectFocused(
			canvas.getByRole("checkbox", { name: "Select map.txt" }),
		);
		await userEvent.tab();
		await expectFocused(row);
		await userEvent.tab();
		await expectFocused(stage);
		await userEvent.keyboard("{Enter}");
		await expect(args.onAction).toHaveBeenCalledOnce();
		await expect(args.onSelect).not.toHaveBeenCalled();
	},
};
export const Updating: Story = {
	globals: { theme: "Midnight" },
	args: { isBusy: true, isSelected: true },
	play: async ({ canvas, userEvent, args }) => {
		await expect(
			canvas.getByRole("checkbox", { name: "Select map.txt" }),
		).toBeChecked();
		await expect(
			canvas.getByRole("button", { name: "Stage map.txt" }),
		).toBeDisabled();
		await userEvent.click(
			canvas.getByRole("button", { name: /map.txt, Modified/ }),
		);
		await expect(args.onSelect).toHaveBeenCalledOnce();
		await expect(args.onAction).not.toHaveBeenCalled();
	},
};
