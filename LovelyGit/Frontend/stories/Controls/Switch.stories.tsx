import type { Meta, StoryObj } from "@storybook/react-vite";
import { useId } from "react";
import { expect, fn } from "storybook/test";
import { Switch } from "@/components/ui/switch";
import { expectFocused } from "../checks";

const meta = {
	title: "Controls/Switch",
	component: Switch,
	parameters: {
		docs: {
			description: {
				component:
					"Applies a preference immediately. Supply a stable label and expose the selection independently of color. Space toggles the focused control.",
			},
		},
	},
	args: { onCheckedChange: fn(), "aria-label": "Wrap long lines" },
	render: function Example(args) {
		const id = useId();
		return (
			<label htmlFor={id} className="inline-flex items-center gap-2">
				<Switch {...args} id={id} />
				Wrap long lines
			</label>
		);
	},
} satisfies Meta<typeof Switch>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Interactive: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const control = canvas.getByRole("switch", { name: "Wrap long lines" });
		await expect(control).not.toBeChecked();
		control.focus();
		await userEvent.keyboard(" ");
		await expectFocused(control);
		await expect(control).toBeChecked();
		await userEvent.keyboard(" ");
		await expect(control).not.toBeChecked();
		await expect(args.onCheckedChange).toHaveBeenCalledTimes(2);
	},
};

export const Disabled: Story = {
	args: { disabled: true },
	play: async ({ canvas, args }) => {
		const control = canvas.getByRole("switch", { name: "Wrap long lines" });
		control.click();
		await expect(control).not.toBeChecked();
		await expect(args.onCheckedChange).not.toHaveBeenCalled();
	},
};
