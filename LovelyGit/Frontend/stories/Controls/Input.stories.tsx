import type { Meta, StoryObj } from "@storybook/react-vite";
import { useId } from "react";
import { expect } from "storybook/test";
import { Input } from "@/components/ui/input";
import { expectFocused } from "../checks";

const meta = {
	title: "Controls/Input",
	component: Input,
	parameters: {
		docs: {
			description: {
				component:
					"Use a persistent label. Connect validation feedback with aria-describedby and set aria-invalid when a field needs correction.",
			},
		},
	},
	render: function Example(args) {
		const id = useId();
		return (
			<label htmlFor={id}>
				Branch name
				<Input {...args} id={id} />
			</label>
		);
	},
} satisfies Meta<typeof Input>;
export default meta;
type Story = StoryObj<typeof meta>;

export const BranchName: Story = {
	play: async ({ canvas, userEvent }) => {
		const input = canvas.getByRole("textbox", { name: "Branch name" });
		await userEvent.type(input, "feature/東京");
		await expectFocused(input);
		await expect(input).toHaveValue("feature/東京");
		await userEvent.clear(input);
		await expect(input).toHaveValue("");
	},
};

export const ReadOnly: Story = {
	args: { readOnly: true, defaultValue: "main" },
	play: async ({ canvas, userEvent }) => {
		const input = canvas.getByRole("textbox", { name: "Branch name" });
		await userEvent.type(input, "/changed");
		await expect(input).toHaveValue("main");
	},
};
