import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, waitFor, within } from "storybook/test";
import { LovelyToaster } from "@/components/Toasts/LovelyToaster";
import { getToastSnapshot, resetToastsForTests, toast } from "@/lib/toast";
import {
	expectFits,
	expectFocused,
	expectFullyVisible,
	expectPointerTarget,
} from "../checks";

const meta = {
	title: "Working changes/LovelyToaster",
	component: LovelyToaster,
	parameters: {
		docs: {
			description: {
				component:
					"Shows up to four notifications, newest first. Errors announce as alerts. Other updates use status. Pointer hover and keyboard focus pause expiry. Use Tab to reach Dismiss notification, then Enter or Escape. Focus moves to the next notice or back to the previous control. Long messages wrap in a scrollable area. Working Changes gives messages a dedicated space above its files.",
			},
		},
	},
	render: () => (
		<>
			<button
				type="button"
				onClick={() => toast.info("Nothing to push", { duration: 0 })}
			>
				Check remote
			</button>
			<LovelyToaster />
		</>
	),
	beforeEach: () => {
		resetToastsForTests();
		return resetToastsForTests;
	},
} satisfies Meta<typeof LovelyToaster>;
export default meta;
type Story = StoryObj<typeof meta>;
export const EmptyAndDismiss: Story = {
	play: async ({ canvas, userEvent }) => {
		await expect(
			canvas.queryByRole("region", { name: "Notifications" }),
		).not.toBeInTheDocument();
		const trigger = canvas.getByRole("button", { name: "Check remote" });
		await userEvent.click(trigger);
		await expectFullyVisible(await canvas.findByText("Nothing to push"));
		await expectFocused(trigger);
		await userEvent.tab();
		await expectFocused(
			canvas.getByRole("button", { name: "Dismiss notification" }),
		);
		await userEvent.keyboard("{Enter}");
		await waitFor(() =>
			expect(canvas.queryByText("Nothing to push")).not.toBeInTheDocument(),
		);
		await expectFocused(trigger);
	},
};

export const LoadingThenFailure: Story = {
	globals: { theme: "Midnight" },
	play: async ({ canvas, userEvent }) => {
		const id = toast.loading("Checking upstream");
		await expectFullyVisible(await canvas.findByRole("status"));
		const close = canvas.getByRole("button", { name: "Dismiss notification" });
		await expectPointerTarget(close);
		await userEvent.hover(close);
		toast.error("Fetch failed", {
			id,
			description: "Remote unavailable. Check your connection.",
			duration: 0,
		});
		await expect(await canvas.findByRole("alert")).toHaveTextContent(
			"Remote unavailable.",
		);
		await expect(canvas.queryByRole("status")).not.toBeInTheDocument();
		await expect(close).toHaveAccessibleDescription(
			/Fetch failed.*Check your connection/,
		);
		await expect(
			canvas.getAllByRole("button", { name: "Dismiss notification" }),
		).toHaveLength(1);
	},
};

export const BoundedStack: Story = {
	play: async ({ canvas, userEvent }) => {
		const trigger = canvas.getByRole("button", { name: "Check remote" });
		trigger.focus();
		toast.info("Expired", { duration: 0 });
		toast.success("Created Harbor", { duration: 0 });
		toast.info("Two commits ahead", { duration: 0 });
		toast.loading("Checking upstream");
		toast.warning("Repository unavailable", {
			duration: 0,
			description: `Z:/Work/${"feature-".repeat(48)}`,
		});
		const region = await canvas.findByRole("region", { name: "Notifications" });
		await expectFullyVisible(
			await within(region).findByText("Repository unavailable"),
		);
		await expectFits(region);
		await expect(canvas.queryByText("Expired")).not.toBeInTheDocument();
		const buttons = within(region).getAllByRole("button", {
			name: "Dismiss notification",
		});
		await expect(buttons).toHaveLength(4);
		await expect(buttons[0]).toHaveAccessibleDescription(
			/Repository unavailable/,
		);
		await userEvent.tab();
		await expectFocused(buttons[0]);
		await userEvent.keyboard("{Escape}");
		await expectFocused(buttons[1]);
		await waitFor(() =>
			expect(
				canvas.queryByText("Repository unavailable"),
			).not.toBeInTheDocument(),
		);
		await expect(getToastSnapshot()).toHaveLength(3);
		await expectFits(region);
	},
};
