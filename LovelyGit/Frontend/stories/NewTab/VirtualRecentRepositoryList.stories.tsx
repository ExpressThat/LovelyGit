import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { VirtualRecentRepositoryList } from "@/components/NewTab/VirtualRecentRepositoryList";

import { expectFocused } from "../checks";

const meta = {
	title: "New tab/VirtualRecentRepositoryList",
	component: VirtualRecentRepositoryList,

	args: {
		repositories: Array.from({ length: 1000 }, (_, i) => ({
			id: String(i + 1),
			name: `Project ${i + 1}`,
			path: `Z:/Work/${i + 1}`,
		})),
		onOpen: fn(),
		onRemove: fn(async () => {}),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Shows a window into a long list. Move focus with the arrow keys or jump to either end with Home and End. Enter opens only the focused repository.",
			},
		},
	},
} satisfies Meta<typeof VirtualRecentRepositoryList>;
export default meta;
type Story = StoryObj<typeof meta>;

export const ThousandFolders: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const first = canvas.getByRole("button", { name: /Project 1 / });
		await userEvent.click(first);
		await userEvent.keyboard("{End}");
		const last = await canvas.findByRole("button", { name: /Project 1000 / });
		await expectFocused(last);
		const item = last.closest("li");
		await expect(item).toHaveAttribute("aria-posinset", "1000");
		await expect(item).toHaveAttribute("aria-setsize", "1000");
		await expect(canvas.getAllByRole("button").length).toBeLessThan(40);
		await expect(args.onOpen).toHaveBeenCalledTimes(1);
		await userEvent.keyboard("{Enter}");
		await expect(args.onOpen).toHaveBeenLastCalledWith("1000");
		await userEvent.keyboard("{Home}");
		await expectFocused(
			await canvas.findByRole("button", { name: /Project 1 / }),
		);
		await expect(args.onRemove).not.toHaveBeenCalled();
	},
};
