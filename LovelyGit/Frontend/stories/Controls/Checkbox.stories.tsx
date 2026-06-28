import type { Meta, StoryObj } from "@storybook/react-vite";
import { useId } from "react";
import { expect, fn } from "storybook/test";
import { Checkbox } from "@/components/ui/checkbox";
import { expectFocused } from "../checks";

const meta = {
	title: "Controls/Checkbox",
	component: Checkbox,
	parameters: {
		docs: {
			description: {
				component:
					"Toggles an option before the user confirms a command. Supply a stable label and expose the selection independently of color. Space toggles the focused control.",
			},
		},
	},
	args: { onCheckedChange: fn(), "aria-label": "Include untracked files" },
	render: function Example(args) {
		const id = useId();
		return (
			<label htmlFor={id} className="inline-flex items-center gap-2">
				<Checkbox {...args} id={id} />
				Include untracked files
			</label>
		);
	},
} satisfies Meta<typeof Checkbox>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Interactive: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const control = canvas.getByRole("checkbox", {
			name: "Include untracked files",
		});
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
		const control = canvas.getByRole("checkbox", {
			name: "Include untracked files",
		});
		control.click();
		await expect(control).not.toBeChecked();
		await expect(args.onCheckedChange).not.toHaveBeenCalled();
	},
};
