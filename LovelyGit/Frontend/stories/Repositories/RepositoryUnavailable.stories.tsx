import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor } from "storybook/test";
import { RepositoryUnavailable } from "@/components/RepositoryUnavailable";
import { RepositoryProvider } from "@/lib/repositoryContext";

const meta = {
	title: "Repositories/RepositoryUnavailable",
	component: RepositoryUnavailable,
	decorators: [
		(Story) => (
			<RepositoryProvider>
				<Story />
			</RepositoryProvider>
		),
	],
	args: {
		checking: false,
		error: "The drive containing this repository is offline.",
		retry: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Retry a disconnected drive or locate a moved repository while keeping the original tab. Escape cancels the location form and returns focus to its trigger. Removing the entry requires a separate confirmation.",
			},
		},
	},
} satisfies Meta<typeof RepositoryUnavailable>;
export default meta;
type Story = StoryObj<typeof meta>;

export const CancelLocation: Story = {
	globals: { theme: "Midnight" },
	play: async ({ canvas, userEvent, args }) => {
		await canvas.findByText("Z:/Work/Harbor");
		const trigger = await canvas.findByRole("button", {
			name: "Locate folder",
		});
		await userEvent.click(trigger);
		const field = canvas.getByRole("textbox", {
			name: "New repository folder",
		});
		await expect(field).toHaveFocus();
		await userEvent.type(field, "Z:/Wrong{Escape}");
		await expect(
			canvas.getByRole("button", { name: "Locate folder" }),
		).toHaveFocus();
		await expect(canvas.getByText("Z:/Work/Harbor")).toBeVisible();
		await expect(args.retry).not.toHaveBeenCalled();
	},
};

export const Offline: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const panel = canvas.getByRole("region", {
			name: "Repository unavailable",
		});
		await waitFor(async () => {
			await expect(getComputedStyle(panel).opacity).toBe("1");
		});
		await expect(await canvas.findByText("Z:/Work/Harbor")).toBeVisible();
		await userEvent.click(canvas.getByRole("button", { name: "Remove entry" }));
		await expect(canvas.getByRole("status")).toHaveTextContent(
			"All files on disk",
		);
		await userEvent.click(canvas.getByRole("button", { name: "Cancel" }));
		await expect(canvas.getByText("Z:/Work/Harbor")).toBeVisible();
		await userEvent.click(canvas.getByRole("button", { name: "Try again" }));
		await expect(args.retry).toHaveBeenCalledTimes(1);
	},
};
export const Checking: Story = {
	args: { checking: true },
	play: async ({ canvas }) => {
		const panel = canvas.getByRole("region", {
			name: "Repository unavailable",
		});
		await waitFor(async () => {
			await expect(getComputedStyle(panel).opacity).toBe("1");
		});
		await expect(
			canvas.getByRole("button", { name: /Checking/ }),
		).toBeDisabled();
		await expect(
			canvas.getByRole("button", { name: "Open another repository" }),
		).toBeEnabled();
	},
};
