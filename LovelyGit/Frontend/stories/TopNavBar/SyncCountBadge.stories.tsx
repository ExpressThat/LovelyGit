import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import {
	SyncCountBadge,
	syncActionLabel,
} from "@/components/TopNavBar/components/SyncCountBadge";
import { Button } from "@/components/ui/button";
import { expectFits, expectFocused } from "../checks";

const meta = {
	title: "Top navigation/SyncCountBadge",
	component: SyncCountBadge,
	args: { count: 1, direction: "incoming", isPartial: false },
	parameters: {
		docs: {
			description: {
				component:
					"Incoming and outgoing counts appear beside their remote action. The badge is decorative. Its button announces the full count, including the lower bound for partial history. Tab focuses the action once. A zero count leaves just the action name.",
			},
		},
	},
	render: (args) => {
		const action = args.direction === "incoming" ? "Pull" : "Push";
		return (
			<Button
				variant="outline"
				aria-label={syncActionLabel(
					action,
					args.count,
					args.direction,
					args.isPartial,
				)}
			>
				{action}
				<SyncCountBadge {...args} />
			</Button>
		);
	},
} satisfies Meta<typeof SyncCountBadge>;
export default meta;
type Story = StoryObj<typeof meta>;

function verifyCount(name: string, text: string): NonNullable<Story["play"]> {
	return async ({ canvas, userEvent }) => {
		const control = canvas.getByRole("button", { name });
		const badge = canvas.getByText(text);
		await expect(badge).toHaveAttribute("aria-hidden", "true");
		await expect(badge).toBeVisible();
		await userEvent.tab();
		await expectFocused(control);
		await expectFits(control);
	};
}

export const OneIncoming: Story = {
	play: verifyCount("Pull, 1 incoming commit", "1"),
};

export const PartialHistory: Story = {
	args: { direction: "outgoing", count: 7, isPartial: true },
	globals: { theme: "Midnight" },
	play: verifyCount("Push, at least 7 outgoing commits", "≥7"),
};

export const CappedDisplay: Story = {
	args: { count: 138 },
	play: verifyCount("Pull, 138 incoming commits", "99+"),
};

export const UpToDate: Story = {
	args: { count: 0 },
	play: async ({ canvas }) => {
		const control = canvas.getByRole("button", { name: "Pull" });
		await expect(control).toHaveTextContent(/^Pull$/);
		await expect(control.querySelector("[aria-hidden]")).toBeNull();
	},
};
