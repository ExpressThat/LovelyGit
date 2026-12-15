import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, waitFor, within } from "storybook/test";
import { Tabs } from "@/components/TopNavBar/components/Tabs";
import { commitDraftSubmission, getCommitDraft } from "@/lib/commitDrafts";
import { sampleRepository } from "../../.storybook/fixtureBridge";
import {
	expectFocused,
	expectFullyVisible,
	expectPointerTarget,
} from "../checks";
import { unsentDraft } from "../fixtures/unsentDraft";
import { withRepositories } from "../fixtures/withRepositories";

const meta = {
	title: "Repositories/Tabs",
	component: Tabs,
	decorators: [withRepositories],
	parameters: {
		docs: {
			description: {
				component:
					"Switch saved repositories, close entries or open a new tab. Tab moves between selection and close. Escape cancels the inline close prompt. Unsent drafts require explicit discard. Committing disables close. Once the last tab closes, focus moves to Open new tab.",
			},
		},
	},
} satisfies Meta<typeof Tabs>;
export default meta;
type Story = StoryObj<typeof meta>;

export const SwitchAndClose: Story = {
	play: async ({ canvas, userEvent }) => {
		const select = await canvas.findByRole("button", { name: "Harbor" });
		const add = canvas.getByRole("button", { name: "Open new tab" });
		await userEvent.click(add);
		await expectFullyVisible(await canvas.findByText("New Tab"));
		await expect(select).not.toHaveAttribute("aria-current");
		select.focus();
		await userEvent.keyboard("{Enter}");
		await waitFor(() => expect(select).toHaveAttribute("aria-current", "page"));
		await userEvent.tab();
		const close = canvas.getByRole("button", { name: "Close Harbor tab" });
		await expectFocused(close);
		await userEvent.keyboard(" ");
		await expectFocused(canvas.getByRole("button", { name: /Sure/ }));
		await userEvent.keyboard("{Escape}");
		await expectFocused(close);
		await userEvent.keyboard("{Enter}{Enter}");
		await waitFor(() => expect(select).not.toBeInTheDocument());
		await expectFocused(add);
		await expectFullyVisible(await canvas.findByText("New Tab"));
	},
};

export const ProtectDraft: Story = {
	globals: { theme: "Midnight" },
	beforeEach: () => unsentDraft(),
	play: async ({ canvas, canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		const close = await canvas.findByRole("button", {
			name: "Close Harbor tab",
		});
		await expectPointerTarget(close);
		await userEvent.click(close);
		const dialog = await body.findByRole("alertdialog", {
			name: /Remove Harbor/,
		});
		await expectFullyVisible(dialog);
		await expect(dialog).toHaveTextContent(/unsent commit/);
		await expectFocused(
			within(dialog).getByRole("button", { name: "Keep repository" }),
		);
		await userEvent.keyboard("{Escape}");
		await expectFocused(close);
		await expect(getCommitDraft(sampleRepository.id).normal.title).toBe(
			"Check tide marks",
		);
		await userEvent.keyboard("{Enter}");
		await userEvent.click(
			await body.findByRole("button", { name: /Discard draft/ }),
		);
		await waitFor(() => expect(close).not.toBeInTheDocument());
		await expectFocused(canvas.getByRole("button", { name: "Open new tab" }));
		await expect(getCommitDraft(sampleRepository.id).normal.title).toBe("");
		await expectFullyVisible(await canvas.findByText("New Tab"));
	},
};

export const PendingCommit: Story = {
	beforeEach: () => {
		const clear = unsentDraft();
		const submission = commitDraftSubmission(sampleRepository.id, false);
		submission.setIsCommitting(true);
		return clear;
	},
	play: async ({ canvas, userEvent }) => {
		const select = await canvas.findByRole("button", { name: "Harbor" });
		await expect(
			canvas.getByRole("button", { name: "Committing in Harbor" }),
		).toBeDisabled();
		select.focus();
		await userEvent.tab();
		await expectFocused(canvas.getByRole("button", { name: "Open new tab" }));
	},
};
