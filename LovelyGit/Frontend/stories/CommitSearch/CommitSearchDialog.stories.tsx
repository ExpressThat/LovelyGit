import type { Meta, StoryObj } from "@storybook/react-vite";
import { useState } from "react";
import { expect, fn, within } from "storybook/test";
import { CommitSearchDialog } from "@/components/CommitSearch/CommitSearchDialog";
import { Button } from "@/components/ui/button";
import {
	archiveHash,
	disconnectOnce,
	holdDeepSearch,
	incompleteHistory,
} from "../../.storybook/commitSearchFixture";
import { sampleRepository } from "../../.storybook/fixtureBridge";
import {
	expectFits,
	expectFocused,
	expectFullyVisible,
	expectOverlayCleanup,
	expectPointerTarget,
	expectZoomedDialogFits,
} from "../checks";

const meta = {
	title: "History/CommitSearchDialog",
	component: CommitSearchDialog,
	args: {
		open: false,
		repositoryId: sampleRepository.id,
		onOpenChange: fn(),
		onSelectCommit: fn(),
	},
	render: function Search(args) {
		const [open, setOpen] = useState(args.open);
		return (
			<>
				<Button onClick={() => setOpen(true)}>Search history</Button>
				<CommitSearchDialog
					{...args}
					open={open}
					onOpenChange={(next) => {
						setOpen(next);
						args.onOpenChange(next);
					}}
				/>
			</>
		);
	},
	parameters: {
		docs: {
			description: {
				component:
					"Ctrl F opens local history for the selected repository. The parent controls open and receives the selected hash. Enter two or more characters for each nonempty text or author field. Dates include the full UTC day. Arrow keys move the selection and Enter opens the announced commit. Editing filters cancels the old scan. Search deeper continues a bounded search. If a branch is unreadable, the warning keeps other matches available. Retry after restoring the missing history. Stop search and Retry search keep the filters and return focus to the input. Escape closes the dialog and releases the search. Try ‘update’ for partial results or ‘offline’ for a read error.",
			},
		},
	},
} satisfies Meta<typeof CommitSearchDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

async function findSearch(canvasElement: HTMLElement) {
	const body = within(canvasElement.ownerDocument.body);
	const dialog = await body.findByRole("dialog");
	await expectFullyVisible(dialog);
	const input = body.getByRole("textbox", { name: "Search commit history" });
	await expectFocused(input);
	return { body, dialog, input };
}

export const KeyboardSelection: Story = {
	play: async ({ args, canvas, canvasElement, userEvent }) => {
		const trigger = canvas.getByRole("button", { name: "Search history" });
		await userEvent.click(trigger);
		const { body, input } = await findSearch(canvasElement);
		await userEvent.type(input, "update");
		await userEvent.click(
			await body.findByRole("button", { name: "Search deeper" }),
		);
		await expectFocused(input);
		await body.findByRole("button", { name: /Update help page/ });
		await userEvent.keyboard("{ArrowDown}");
		await expect(body.getByText(/Selected 2 of 3/)).toHaveTextContent(
			"Update archive index",
		);
		await userEvent.keyboard("{Enter}");
		await expect(args.onSelectCommit).toHaveBeenCalledTimes(1);
		await expect(args.onSelectCommit).toHaveBeenCalledWith(archiveHash);
		await expectOverlayCleanup(canvasElement);
		await expectFocused(trigger);
	},
};

export const ReplaceAndCancel: Story = {
	globals: { theme: "Midnight" },
	play: async ({ args, canvas, canvasElement, userEvent }) => {
		const trigger = canvas.getByRole("button", { name: "Search history" });
		await userEvent.click(trigger);
		const { body, input } = await findSearch(canvasElement);
		await userEvent.type(input, "update");
		const old = await body.findByRole("button", {
			name: /Update search labels/,
		});
		await userEvent.keyboard("x{Enter}");
		await expect(old).not.toBeInTheDocument();
		await expect(await body.findByText(/No commits match/)).toBeVisible();
		await userEvent.keyboard("{Escape}");
		await expectOverlayCleanup(canvasElement);
		await expectFocused(trigger);
		await expect(args.onSelectCommit).not.toHaveBeenCalled();
	},
};

export const RetryWithFilters: Story = {
	play: async ({ args, canvas, canvasElement, userEvent }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: "Search history" }),
		);
		const { body, dialog, input } = await findSearch(canvasElement);
		await userEvent.type(input, "offline");
		await expect(await body.findByRole("alert")).toHaveTextContent(
			"Cannot read",
		);
		await userEvent.clear(input);
		await userEvent.click(
			body.getByRole("button", { name: "Advanced commit filters" }),
		);
		await userEvent.type(body.getByLabelText("Filter by author"), "Ross");
		const match = await body.findByRole("button", {
			name: /Update archive index/,
		});
		await expectFullyVisible(match);
		await expect(match).toBeEnabled();
		await expect(body.queryByRole("alert")).toBeNull();
		await expect(args.onSelectCommit).not.toHaveBeenCalled();
		await expectZoomedDialogFits(dialog);
	},
};

export const BoundedHistory: Story = {
	globals: { theme: "Midnight" },
	beforeEach: incompleteHistory,
	play: async ({ canvas, canvasElement, userEvent }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: "Search history" }),
		);
		const { body, input } = await findSearch(canvasElement);
		await userEvent.type(input, "update");
		const match = await body.findByRole("button", {
			name: /Update search labels/,
		});
		await expectFullyVisible(match);
		await expect(body.getByRole("alert")).toHaveTextContent(
			"Some history is unavailable",
		);
		await expect(
			body.getByRole("button", { name: "Retry search" }),
		).toBeEnabled();
		await expect(
			body.getByRole("button", { name: "Search deeper" }),
		).toBeEnabled();
		await expect(input).toHaveFocus();
	},
};

export const CollapsedScope: Story = {
	play: async ({ canvas, canvasElement, userEvent }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: "Search history" }),
		);
		const { body, input } = await findSearch(canvasElement);
		const toggle = body.getByRole("button", {
			name: "Advanced commit filters",
		});
		await userEvent.click(toggle);
		const field = body.getByRole("combobox", {
			name: "Limit search to branch or tag",
		});
		await userEvent.type(field, "mai");
		await body.findByRole("option", { name: "main Local" });
		await userEvent.keyboard("{Enter}");
		await expect(field).toHaveValue("main");
		await userEvent.click(toggle);
		await userEvent.type(input, "archive");
		await expectFullyVisible(
			await body.findByRole("button", { name: /Update archive index/ }),
		);
		await expect(toggle).toHaveAttribute("aria-expanded", "false");
	},
};

export const ReconnectedDrive: Story = {
	beforeEach: disconnectOnce,
	play: async ({ canvas, canvasElement, userEvent }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: "Search history" }),
		);
		const { body, dialog, input } = await findSearch(canvasElement);
		await userEvent.type(input, "update");
		await expect(await body.findByRole("alert")).toHaveTextContent(
			"Cannot read",
		);
		await userEvent.tab();
		await expectFocused(
			body.getByRole("button", { name: "Advanced commit filters" }),
		);
		await userEvent.tab();
		const retry = body.getByRole("button", { name: "Retry search" });
		await expectFocused(retry);
		await expectPointerTarget(retry);
		await expectZoomedDialogFits(dialog);
		await userEvent.keyboard("{Enter}");
		await expectFocused(input);
		await expect(input).toHaveValue("update");
		await expectFullyVisible(
			await body.findByRole("button", { name: /Update search labels/ }),
		);
		await expect(body.queryByRole("alert")).toBeNull();
	},
};

export const StopDeepSearch: Story = {
	globals: { theme: "Midnight" },
	beforeEach: holdDeepSearch,
	play: async ({ args, canvas, canvasElement, userEvent }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: "Search history" }),
		);
		const { body, dialog, input } = await findSearch(canvasElement);
		await userEvent.type(input, "update");
		await userEvent.click(
			await body.findByRole("button", { name: "Search deeper" }),
		);
		const stop = await body.findByRole("button", { name: "Stop search" });
		await expectPointerTarget(stop);
		await userEvent.click(stop);
		await expectFocused(input);
		await expect(body.getByText("Search stopped.")).toBeVisible();
		await userEvent.keyboard("{Enter}");
		await expect(args.onSelectCommit).not.toHaveBeenCalled();
		await expect(
			body.getByRole("button", { name: "Retry search" }),
		).toBeEnabled();
		dialog.style.maxWidth = "340px";
		await expectFits(dialog);
		await expectZoomedDialogFits(dialog);
	},
};
