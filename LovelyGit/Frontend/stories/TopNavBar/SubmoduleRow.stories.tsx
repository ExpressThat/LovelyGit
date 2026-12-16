import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { SubmoduleRow } from "@/components/TopNavBar/components/SubmoduleRow";
import { moduleRow, moduleRows } from "../../.storybook/submoduleFixture";
import { expectFits, expectFocused } from "../checks";

const meta = {
	title: "Submodules/Row",
	component: SubmoduleRow,
	args: {
		submodule: moduleRow,
		disabled: false,
		busy: false,
		onRun: fn(),
		onDeinitialize: fn(),
	},
	render: (args) => (
		<div className="max-w-lg">
			<SubmoduleRow {...args} />
		</div>
	),
	parameters: {
		docs: {
			description: {
				component:
					"Shows the local and recorded commit for a nested checkout. A row exposes Initialize or the available management actions. Keyboard users tab through enabled buttons, each described by the submodule path. An unverifiable checkout cannot be deinitialized.",
			},
		},
	},
} satisfies Meta<typeof SubmoduleRow>;
export default meta;
type Story = StoryObj<typeof meta>;
export const Current: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const sync = canvas.getByRole("button", { name: "Sync URLs" });
		await expect(sync).toHaveAccessibleDescription(moduleRow.path);
		sync.focus();
		await userEvent.keyboard("{Enter}");
		await expect(args.onRun).toHaveBeenCalledWith("Synchronize");
		await userEvent.tab();
		await expectFocused(canvas.getByRole("button", { name: "Update" }));
		await expectFits(canvas.getByRole("article"));
	},
};
export const NotInitialized: Story = {
	args: { submodule: moduleRows[2] },
	play: async ({ canvas, userEvent, args }) => {
		await userEvent.click(canvas.getByRole("button", { name: "Initialize" }));
		await expect(args.onRun).toHaveBeenCalledWith("Initialize");
		await expect(
			canvas.queryByRole("button", { name: /Deinitialize/ }),
		).toBeNull();
	},
};
export const SyncInProgress: Story = {
	args: { busy: true, disabled: true, busyAction: "Synchronize" },
	play: async ({ canvas }) => {
		await expect(canvas.getByRole("article")).toHaveAttribute(
			"aria-busy",
			"true",
		);
		for (const button of canvas.getAllByRole("button"))
			await expect(button).toBeDisabled();
	},
};
