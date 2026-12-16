import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { CommitIdentityDialog } from "@/components/WorkingChanges/CommitIdentityDialog";
import { localIdentity } from "../../.storybook/identityFixture";
import {
	expectFits,
	expectFocused,
	expectFullyVisible,
	expectZoomedDialogFits,
} from "../checks";

const meta = {
	title: "Working changes/Commit identity editor",
	component: CommitIdentityDialog,
	args: {
		identity: localIdentity,
		open: true,
		error: null,
		isLoading: false,
		isSaving: false,
		clearing: false,
		onClear: fn(async () => false),
		onSave: fn(async () => false),
		onOpenChange: fn(),
		onReload: fn(async () => {}),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Shows the saved source of each value in identity. The open prop controls visibility. Enter submits onSave and Use Git defaults calls onClear. While isSaving is true, clearing selects the progress label and dismissal is locked. An error with no identity offers onReload. Focus moves to the title while loading and to Name when the read succeeds. Source labels stay readable while the form enters and saves. Escape requests closure through onOpenChange and finalFocus returns to the trigger.",
			},
		},
	},
} satisfies Meta<typeof CommitIdentityDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

export const FirstCommit: Story = {
	args: {
		identity: {
			name: null,
			email: null,
			nameSource: "Missing",
			emailSource: "Missing",
			hasRepositoryOverride: false,
			isComplete: false,
		},
	},
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		const panel = await body.findByRole("dialog");
		await expectFullyVisible(panel);
		await expectFits(panel);
		await expectZoomedDialogFits(panel);
		const name = body.getByRole("textbox", { name: "Name" });
		await expectFullyVisible(name);
		await expectFocused(name);
		await expect(name).toHaveAccessibleDescription("Not set");
		await expect(
			body.queryByRole("button", { name: "Use Git defaults" }),
		).toBeNull();
		await userEvent.keyboard("Lee{Enter}");
		await expect(args.onSave).not.toHaveBeenCalled();
		await userEvent.tab();
		await expectFocused(body.getByRole("textbox", { name: "Email" }));
		await userEvent.keyboard("lee@example.invalid{Enter}");
		await expect(args.onSave).toHaveBeenCalledWith(
			"Lee",
			"lee@example.invalid",
		);
	},
};
export const InvalidEmail: Story = {
	globals: { theme: "Midnight" },
	args: {
		error: "Enter a valid commit email address.",
		identity: {
			...localIdentity,
			email: "invalid",
			name: "Morgan ".repeat(22),
		},
	},
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		const panel = await body.findByRole("dialog");
		await expectFullyVisible(panel);
		await expectFullyVisible(body.getByRole("alert"));
		await expect(body.getByRole("alert")).toHaveTextContent(
			"valid commit email",
		);
		await expectFocused(body.getByRole("textbox", { name: "Email" }));
		await expectFits(panel);
		await userEvent.keyboard("{Escape}");
		await expect(args.onOpenChange).toHaveBeenCalledWith(false);
		await expect(args.onSave).not.toHaveBeenCalled();
	},
};
export const UncertainResult: Story = {
	args: {
		identity: null,
		error:
			"Git may still be running. Reload the identity to check the result before editing again.",
	},
	play: async ({ canvasElement, args, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("dialog"));
		await expect(body.queryByRole("textbox")).toBeNull();
		await expectFocused(body.getByRole("button", { name: "Reload identity" }));
		await userEvent.keyboard("{Enter}");
		await expect(args.onReload).toHaveBeenCalledOnce();
		await expectFocused(body.getByRole("heading", { name: "Commit identity" }));
		await expect(args.onSave).not.toHaveBeenCalled();
	},
};

export const SavingInDarkMode: Story = {
	globals: { theme: "Midnight" },
	args: { isSaving: true },
	play: async ({ canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		const panel = await body.findByRole("dialog");
		await expectFullyVisible(panel);
		await expect(body.getByRole("status")).toHaveTextContent(
			"Saving commit identity",
		);
		for (const source of within(panel).getAllByText("Repository")) {
			await expectFullyVisible(source);
		}
		await expect(
			body.getByRole("button", { name: "Save for this repository" }),
		).toBeDisabled();
		await expectZoomedDialogFits(panel);
		await userEvent.keyboard("{Escape}");
		await expect(args.onOpenChange).not.toHaveBeenCalled();
	},
};
