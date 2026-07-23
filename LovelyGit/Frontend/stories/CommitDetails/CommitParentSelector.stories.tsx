import type { Meta, StoryObj } from "@storybook/react-vite";
import { useState } from "react";
import { expect, fn } from "storybook/test";
import { CommitParentSelector } from "@/components/CommitDetails/CommitParentSelector";
import { expectFocused } from "../checks";

const meta = {
	title: "Commit details/CommitParentSelector",
	component: CommitParentSelector,
	parameters: {
		docs: {
			description: {
				component:
					"Chooses the comparison base for a merge commit. Arrow keys wrap across parents. Home and End jump to the first and last parent. Only the selected parent is in the tab order.",
			},
		},
	},
	args: {
		busy: false,
		selectedIndex: 0,
		parents: ["a".repeat(40), "b".repeat(40), "c".repeat(40)],
		onChange: fn(),
	},
	render: function Controlled(args) {
		const [selected, setSelected] = useState(args.selectedIndex);
		return (
			<CommitParentSelector
				{...args}
				selectedIndex={selected}
				onChange={(index) => {
					setSelected(index);
					args.onChange(index);
				}}
			/>
		);
	},
} satisfies Meta<typeof CommitParentSelector>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Merge: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const first = canvas.getByRole("button", { name: /parent 1,/ });
		const last = canvas.getByRole("button", { name: /parent 3,/ });
		first.focus();
		await userEvent.keyboard("{ArrowLeft}");
		await expectFocused(last);
		await expect(last).toHaveAttribute("aria-pressed", "true");
		await expect(args.onChange).toHaveBeenLastCalledWith(2);
		await userEvent.keyboard("{Home}");
		await expectFocused(first);
		await expect(first).toHaveAttribute("aria-pressed", "true");
	},
};

export const Refreshing: Story = {
	args: { busy: true },
	play: async ({ canvas, args }) => {
		for (const button of canvas.getAllByRole("button"))
			await expect(button).toBeDisabled();
		await expect(args.onChange).not.toHaveBeenCalled();
	},
};
