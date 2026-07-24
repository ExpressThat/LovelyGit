import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { WorkingChangesPager } from "@/components/WorkingChanges/WorkingChangesPager";
import { expectFits, expectFocused } from "../checks";

const meta = {
	title: "Working changes/WorkingChangesPager",
	component: WorkingChangesPager,
	parameters: {
		docs: {
			description: {
				component:
					"Pages through a large set of files. The parent loads the requested zero-based offset. The status announces a one-based range. Busy controls keep keyboard focus during an update.",
			},
		},
	},
	args: {
		isBusy: false,
		label: "Unstaged files",
		onPageChange: fn(),
		offset: 0,
		pageLength: 250,
		totalCount: 501,
	},
} satisfies Meta<typeof WorkingChangesPager>;
export default meta;
type Story = StoryObj<typeof meta>;

export const FirstPage: Story = {
	play: async ({ canvas, args, userEvent }) => {
		const nav = canvas.getByRole("navigation", { name: args.label });
		await expectFits(nav);
		await expect(canvas.getByRole("status")).toHaveTextContent("1–250 of 501");
		await expect(
			canvas.getByRole("button", { name: "First file page" }),
		).toBeDisabled();
		const next = canvas.getByRole("button", { name: "Next file page" });
		next.focus();
		await expectFocused(next);
		await userEvent.keyboard("{Enter}");
		await expect(args.onPageChange).toHaveBeenCalledTimes(1);
		await expect(args.onPageChange).toHaveBeenCalledWith(250);
	},
};

export const LastPage: Story = {
	args: { offset: 500, pageLength: 1 },
	play: async ({ canvas, userEvent, args }) => {
		await expect(canvas.getByRole("status")).toHaveTextContent(
			"501–501 of 501",
		);
		await expect(
			canvas.getByRole("button", { name: "Next file page" }),
		).toBeDisabled();
		await userEvent.click(
			canvas.getByRole("button", { name: "First file page" }),
		);
		await expect(args.onPageChange).toHaveBeenCalledTimes(1);
		await expect(args.onPageChange).toHaveBeenCalledWith(0);
	},
};

export const Loading: Story = {
	args: { isBusy: true, offset: 250 },
	play: async ({ canvas, args, userEvent }) => {
		const next = canvas.getByRole("button", { name: "Next file page" });
		await expect(next).toHaveAttribute("aria-disabled", "true");
		next.focus();
		await userEvent.keyboard("{Enter}");
		await expectFocused(next);
		await expect(args.onPageChange).not.toHaveBeenCalled();
	},
};
