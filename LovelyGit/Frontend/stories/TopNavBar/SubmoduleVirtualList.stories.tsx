import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { SubmoduleVirtualList } from "@/components/TopNavBar/components/SubmoduleVirtualList";
import { moduleRows } from "../../.storybook/submoduleFixture";
import { expectFits } from "../checks";

const meta = {
	title: "Submodules/Virtual list",
	component: SubmoduleVirtualList,
	args: {
		busyPath: null,
		onRun: fn(),
		onDeinitialize: fn(),
		submodules: moduleRows,
	},
	render: (args) => (
		<div className="h-96 max-w-xl">
			<SubmoduleVirtualList {...args} />
		</div>
	),
	parameters: {
		docs: {
			description: {
				component:
					"Renders only the visible submodule rows and a small overscan. Buttons identify their target by path. Tab through available actions or use the panel filter to find a distant row. A pending action disables the list until the refresh completes.",
			},
		},
	},
} satisfies Meta<typeof SubmoduleVirtualList>;
export default meta;
type Story = StoryObj<typeof meta>;
export const Compare: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const ui = within(canvas.getByRole("article", { name: "ui-kit" }));
		await expect(ui.getByText("Different commit")).toBeVisible();
		await expect(
			ui.getByRole("button", { name: /Deinitialize/ }),
		).toBeDisabled();
		await userEvent.click(ui.getByRole("button", { name: "Update" }));
		await expect(args.onRun).toHaveBeenCalledWith("packages/ui-kit", "Update");
		await expectFits(canvas.getByRole("region"));
	},
};
