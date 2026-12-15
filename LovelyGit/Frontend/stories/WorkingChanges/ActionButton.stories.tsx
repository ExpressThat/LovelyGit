import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { SquareCheckBig } from "@/components/icons/lovelyIcons";
import { ActionButton } from "@/components/WorkingChanges/WorkingChangesPanelParts";
import { expectFits, expectFocused } from "../checks";

const meta = {
	title: "Working changes/ActionButton",
	component: ActionButton,
	parameters: {
		docs: {
			description: {
				component:
					"A compact text and icon button. The visible label names the action. Supply an accessible label that includes that text when a group or selection needs more context. Disabled buttons skip the tab order.",
			},
		},
	},
	args: {
		label: "Stage all",
		ariaLabel: "Stage all changes",
		icon: <SquareCheckBig aria-hidden="true" size={14} />,
		disabled: false,
		onClick: fn(),
	},
} satisfies Meta<typeof ActionButton>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Keyboard: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const button = canvas.getByRole("button", { name: "Stage all changes" });
		await expect(button).toHaveTextContent("Stage all");
		await expectFits(button);
		await userEvent.tab();
		await expectFocused(button);
		await userEvent.keyboard(" ");
		await expect(args.onClick).toHaveBeenCalledTimes(1);
	},
};

export const Unavailable: Story = {
	args: { disabled: true, ariaLabel: undefined },
	play: async ({ canvas, args, userEvent }) => {
		const button = canvas.getByRole("button", { name: "Stage all" });
		await expect(button).toBeDisabled();
		await userEvent.tab();
		await expect(button).not.toHaveFocus();
		await expect(args.onClick).not.toHaveBeenCalled();
	},
};
