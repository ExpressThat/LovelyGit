import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { LfsActions } from "@/components/TopNavBar/components/LfsActions";
import { expectFits } from "../checks";

const meta = {
	title: "Git LFS/Actions",
	component: LfsActions,
	args: { available: true, initialized: true, busy: false, onAction: fn() },
	parameters: {
		layout: "padded",
		docs: {
			description: {
				component:
					"Shows hook status and offers repository-local installation, object transfers and a request for prune confirmation. available and initialized describe the native state. busy prevents repeating commands. Tab between enabled buttons and press Enter to send the selected action to onAction.",
			},
		},
	},
} satisfies Meta<typeof LfsActions>;
export default meta;
type Story = StoryObj<typeof meta>;
export const Ready: Story = {
	play: async ({ args, canvas, canvasElement, userEvent }) => {
		await expectFits(canvasElement);
		await userEvent.click(
			canvas.getByRole("button", { name: "Fetch objects" }),
		);
		await expect(args.onAction).toHaveBeenCalledWith("Fetch");
		await userEvent.click(canvas.getByRole("button", { name: "Pull objects" }));
		await expect(args.onAction).toHaveBeenCalledWith("Pull");
	},
};
export const Busy: Story = {
	args: { busy: true },
	play: async ({ canvas }) => {
		for (const button of canvas.getAllByRole("button"))
			await expect(button).toBeDisabled();
	},
};
