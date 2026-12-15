import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { BisectSessionContent } from "@/components/TopNavBar/components/BisectSessionContent";
import { bisectState } from "../../.storybook/bisectFixture";
import { expectFits, expectFullyVisible } from "../checks";

const meta = {
	title: "Top navigation/BisectSessionContent",
	component: BisectSessionContent,
	args: {
		state: bisectState(),
		busyAction: null,
		isLoading: false,
		onRun: fn(),
		onReload: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Good and Bad classify the displayed revision. Skip bypasses an untestable commit. In no-checkout mode, test BISECT_HEAD separately. Reset ends the session. An unreadable candidate can be reloaded or reset, and a completed search reports the first bad commit.",
			},
		},
	},
	render: (args) => (
		<div className="w-80 max-w-full text-foreground">
			<BisectSessionContent {...args} />
		</div>
	),
} satisfies Meta<typeof BisectSessionContent>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Current: Story = {
	play: async ({ canvas, args, userEvent }) => {
		await expectFullyVisible(canvas.getByText("Revision under test"));
		await userEvent.click(
			canvas.getByRole("button", { name: "Skip current revision" }),
		);
		await expect(args.onRun).toHaveBeenCalledWith("Skip");
	},
};
export const Loading: Story = {
	args: { isLoading: true },
	play: async ({ canvas }) => {
		await expect(canvas.getByRole("status")).toHaveTextContent(
			"Reading bisect state",
		);
		await expect(canvas.queryByRole("button")).toBeNull();
	},
};
export const Empty: Story = {
	args: { state: null },
	play: async ({ canvas }) => {
		await expectFullyVisible(canvas.getByText("No active bisect session"));
		await expect(canvas.queryByRole("button")).toBeNull();
	},
};
export const Pending: Story = {
	args: { busyAction: "MarkBad" },
	play: async ({ canvas }) => {
		await expectFullyVisible(canvas.getByText("Revision under test"));
		for (const button of canvas.getAllByRole("button"))
			await expect(button).toBeDisabled();
	},
};
export const MissingRevision: Story = {
	args: {
		state: bisectState({
			revisionError: "Restore access to the revision, then reload.",
			currentCommit: "d".repeat(64),
		}),
	},
	play: async ({ canvas, args, userEvent }) => {
		const error = canvas.getByRole("alert");
		await expectFullyVisible(error);
		await expectFits(error);
		await expect(
			canvas.queryByRole("button", { name: /Mark current/ }),
		).toBeNull();
		await userEvent.click(
			canvas.getByRole("button", { name: "Reload bisect session" }),
		);
		await expect(args.onReload).toHaveBeenCalledOnce();
		await expect(args.onRun).not.toHaveBeenCalled();
	},
};
export const Found: Story = {
	args: { state: bisectState({ firstBadCommit: "e".repeat(64) }) },
	play: async ({ canvas }) => {
		const result = canvas.getByRole("status", {
			name: "First bad commit found",
		});
		await expectFullyVisible(result);
		await expectFits(result);
		await expect(canvas.getByRole("button")).toHaveAccessibleName(
			"Reset bisect session",
		);
	},
};
