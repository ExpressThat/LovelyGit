import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { Button } from "@/components/ui/button";
import { expectFocused } from "../checks";

const meta = {
	title: "Controls/Button",
	component: Button,
	parameters: {
		docs: {
			description: {
				component:
					"Use an action verb for the visible label. Icon-only actions require an accessible name. Reserve the primary variant for the main action in a group.",
			},
		},
	},
	args: { children: "Save changes", type: "button", onClick: fn() },
} satisfies Meta<typeof Button>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Save: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const button = canvas.getByRole("button", { name: "Save changes" });
		button.focus();
		await expectFocused(button);
		await userEvent.keyboard("{Enter}");
		await expect(args.onClick).toHaveBeenCalledTimes(1);
	},
};

export const Disabled: Story = {
	args: { disabled: true },
	play: async ({ canvas, args }) => {
		const button = canvas.getByRole("button", { name: "Save changes" });
		await expect(button).toBeDisabled();
		button.click();
		await expect(args.onClick).not.toHaveBeenCalled();
	},
};
