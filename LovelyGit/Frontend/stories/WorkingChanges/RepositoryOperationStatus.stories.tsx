import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { RepositoryOperationStatus } from "@/components/WorkingChanges/RepositoryOperationStatus";
import { expectFits, expectFocused } from "../checks";

const meta = {
	title: "Working changes/RepositoryOperationStatus",
	component: RepositoryOperationStatus,
	args: {
		conflictCount: 0,
		operation: "Rebase",
		label: "Rebase",
		error: null,
		isBusy: false,
		onContinue: fn(),
		onAbort: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Announces the current operation and number of unresolved files. Tab moves from Abort to Continue when available. The owner opens the confirmation dialog. During a check or mutation both actions are disabled. Detailed errors wrap inside the panel.",
			},
		},
	},
	render: (args) => (
		<div className="w-72 max-w-full text-foreground">
			<RepositoryOperationStatus {...args} />
		</div>
	),
} satisfies Meta<typeof RepositoryOperationStatus>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Ready: Story = {
	play: async ({ canvas, userEvent, args }) => {
		await expect(canvas.getByRole("status")).toHaveTextContent(
			"Rebase in progress",
		);
		await userEvent.tab();
		await expectFocused(canvas.getByRole("button", { name: "Abort rebase" }));
		await userEvent.tab();
		await expectFocused(
			canvas.getByRole("button", { name: "Continue rebase" }),
		);
		await userEvent.keyboard("{Enter}");
		await expect(args.onContinue).toHaveBeenCalledOnce();
	},
};

export const Conflicted: Story = {
	args: {
		operation: "CherryPick",
		label: "Cherry-pick",
		conflictCount: 11,
		error:
			"Git could not continue. Resolve the remaining conflicts and try again.",
	},
	play: async ({ canvas }) => {
		await expectFits(canvas.getByRole("status"));
		await expect(canvas.getByRole("alert")).toHaveTextContent(
			"Git could not continue",
		);
		await expect(
			canvas.getByRole("button", { name: /Resolve and stage/ }),
		).toBeDisabled();
		await expect(
			canvas.getByRole("button", { name: "Abort cherry-pick" }),
		).toBeEnabled();
	},
};

export const Continuing: Story = {
	args: { operation: "Revert", label: "Revert", isBusy: true },
	play: async ({ canvas }) => {
		for (const action of canvas.getAllByRole("button"))
			await expect(action).toBeDisabled();
	},
};
