import type { Meta, StoryObj } from "@storybook/react-vite";
import { createRef } from "react";
import { expect, fn } from "storybook/test";
import { CommitHistoryNotice } from "@/components/CommitGraph/components/CommitHistoryNotice";
import { expectFits, expectFocused, parentOf } from "../checks";

const history = {
	unavailableCommitHash: null,
	error: "The request timed out while opening the repository.",
	isInitialLoading: false,
	isRetrying: false,
	retry: fn(),
	totalRows: 0,
};

const meta = {
	title: "Commit graph/CommitHistoryNotice",
	component: CommitHistoryNotice,
	parameters: {
		docs: {
			description: {
				component:
					"Announces empty history and read failures above the commit table. A nonzero row count keeps earlier commits available. An unreadable object shows its abbreviated hash. Hover for the full identifier. Use Enter or Space to retry. If the branch and worktree list also failed, the same button reloads it. Independent reference failures can be retried without reloading history. The button remains focusable while waiting and ignores repeated activation. On success, historyRef identifies the region that receives focus if the user stayed on Retry.",
			},
		},
	},
	args: { history, historyRef: createRef<HTMLElement>() },
	render: (args) => (
		<div className="w-72 max-w-full">
			<CommitHistoryNotice {...args} />
		</div>
	),
} satisfies Meta<typeof CommitHistoryNotice>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Unreachable: Story = {
	args: {
		history: {
			...history,
			error: `D:/repositories/${"archived-project-".repeat(5)} is unavailable.`,
		},
	},
	play: async ({ canvas, userEvent, args }) => {
		await expect(canvas.getByRole("alert")).toHaveTextContent("unavailable");
		const button = canvas.getByRole("button", {
			name: "Retry loading commit history",
		});
		await expectFits(parentOf(button));
		button.focus();
		await userEvent.keyboard(" ");
		await expect(args.history.retry).toHaveBeenCalledOnce();
	},
};

export const Retrying: Story = {
	globals: { theme: "Midnight" },
	args: { history: { ...history, isRetrying: true, totalRows: 128 } },
	play: async ({ canvas, userEvent, args }) => {
		await expect(canvas.getByRole("status")).toHaveTextContent(
			"Retrying commit history",
		);
		const button = canvas.getByRole("button", {
			name: "Retry loading commit history",
		});
		await expect(button).toHaveAttribute("aria-disabled", "true");
		button.focus();
		await userEvent.keyboard("{Enter}");
		await expectFocused(button);
		await expect(args.history.retry).not.toHaveBeenCalled();
	},
};

export const ReferencesOnly: Story = {
	args: {
		history: { ...history, error: null, totalRows: 128 },
		references: {
			status: "error",
			message: "Couldn’t read HEAD.",
			refresh: fn(),
		},
	},
	play: async ({ canvas, userEvent, args }) => {
		await expect(canvas.getByRole("alert")).toHaveTextContent(
			"Couldn’t load repository references",
		);
		await userEvent.click(
			canvas.getByRole("button", {
				name: "Retry loading repository references",
			}),
		);
		await expect(args.references?.refresh).toHaveBeenCalledOnce();
		await expect(args.history.retry).not.toHaveBeenCalled();
	},
};

export const UnreadableTip: Story = {
	args: {
		history: {
			...history,
			error: null,
			unavailableCommitHash: "deaf".repeat(16),
		},
	},
	play: async ({ canvas, userEvent, args }) => {
		await expect(canvas.getByRole("alert")).toHaveTextContent(
			"Couldn’t read commit history",
		);
		await expect(canvas.getByTitle("deaf".repeat(16))).toHaveTextContent(
			"deafdeafdeaf",
		);
		await expect(canvas.queryByText(/No commits yet/)).toBeNull();
		const button = canvas.getByRole("button", {
			name: "Retry loading commit history",
		});
		await expectFits(parentOf(button));
		await userEvent.click(button);
		await expect(args.history.retry).toHaveBeenCalledOnce();
	},
};
