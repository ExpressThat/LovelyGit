import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, waitFor, within } from "storybook/test";
import { CommitIdentityControl } from "@/components/WorkingChanges/CommitIdentityControl";
import { localIdentity, showIdentity } from "../../.storybook/identityFixture";
import {
	expectFits,
	expectFocused,
	expectFullyVisible,
	expectOverlayCleanup,
	expectZoomedDialogFits,
} from "../checks";

const id = "identity-summary";
const edit = "Edit commit identity";
const meta = {
	title: "Working changes/Commit identity",
	component: CommitIdentityControl,
	args: { disabled: false, repositoryId: id },
	parameters: {
		docs: {
			description: {
				component:
					"Reads the author for repositoryId and opens the editor with Enter. The pencil stays disabled during loading, writes and when the parent sets disabled. Tab moves to Email and Enter saves. Escape keeps the prior identity and restores focus. After a failed read, Enter on Reload identity moves focus to the start of the recovered name. The source labels remain visible during save. A tab switch discards the draft and ignores late replies.",
			},
		},
	},
} satisfies Meta<typeof CommitIdentityControl>;
export default meta;
type Story = StoryObj<typeof meta>;

export const SaveAndClear: Story = {
	beforeEach: () =>
		showIdentity(id, {
			failure:
				"Git config.lock already exists. Wait for the other operation to finish.",
		}),
	play: async ({ canvas, canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(
			await canvas.findByText("Quinn Ellis <quinn@example.invalid>"),
		);
		const trigger = canvas.getByRole("button", { name: edit });
		trigger.focus();
		await userEvent.keyboard("{Enter}");
		const panel = await body.findByRole("dialog", { name: "Commit identity" });
		await expectFullyVisible(panel);
		const form = within(panel);
		const name = form.getByRole("textbox", { name: "Name" });
		await expectFullyVisible(name);
		await expectFocused(name);
		await expectFits(panel);
		await expectZoomedDialogFits(panel);
		await userEvent.clear(name);
		const save = form.getByRole("button", { name: "Save for this repository" });
		await expect(save).toBeDisabled();
		await userEvent.keyboard("Morgan North");
		await userEvent.tab();
		const email = form.getByRole("textbox", { name: "Email" });
		await expectFocused(email);
		await userEvent.clear(email);
		await userEvent.keyboard("north@example.invalid{Enter}");
		await expect(await form.findByRole("alert")).toHaveTextContent(
			"config.lock",
		);
		await expectFocused(name);
		await expect(email).toHaveValue("north@example.invalid");
		await userEvent.click(save);
		await expectFocused(trigger);
		await expectOverlayCleanup(canvasElement);
		await expectFullyVisible(
			await canvas.findByText("Morgan North <north@example.invalid>"),
		);
		await userEvent.keyboard("{Enter}");
		await expectFullyVisible(await body.findByRole("dialog"));
		const reset = body.getByRole("button", { name: "Use Git defaults" });
		await expectFullyVisible(reset);
		await userEvent.click(reset);
		await expectFocused(trigger);
		await expectOverlayCleanup(canvasElement);
		await expectFullyVisible(
			await canvas.findByText("Robin Vale <robin@example.invalid>"),
		);
		await expect(canvas.getByText("Git defaults")).toBeVisible();
	},
};
export const Recovery: Story = {
	globals: { theme: "Midnight" },
	beforeEach: () =>
		showIdentity(id, {
			offline: true,
			identity: {
				...localIdentity,
				nameSource: "Worktree",
				emailSource: "Environment",
			},
		}),
	play: async ({ canvas, canvasElement, userEvent }) => {
		await expectFullyVisible(
			await canvas.findByText("Commit identity unavailable"),
		);
		const trigger = canvas.getByRole("button", { name: edit });
		await userEvent.click(trigger);
		const body = within(canvasElement.ownerDocument.body);
		const panel = await body.findByRole("dialog");
		await expectFullyVisible(panel);
		const form = within(panel);
		await expect(form.queryByRole("textbox")).toBeNull();
		await expect(form.getByRole("alert")).toHaveTextContent("offline");
		await expectFocused(form.getByRole("button", { name: "Reload identity" }));
		await userEvent.keyboard("{Enter}");
		const name = await form.findByRole("textbox", { name: "Name" });
		await expectFullyVisible(name);
		await expectFocused(name);
		await expect(name).toHaveAccessibleDescription("Worktree");
		await expect(name).toHaveValue("Quinn Ellis");
		await expect(name).toHaveProperty("selectionStart", 0);
		await expect(name).toHaveProperty("selectionEnd", 0);
		await expect(
			form.getByRole("textbox", { name: "Email" }),
		).toHaveAccessibleDescription("Environment");
		await userEvent.type(name, " draft");
		await userEvent.keyboard("{Escape}");
		await expectFocused(trigger);
		await expectOverlayCleanup(canvasElement);
		await expectFullyVisible(await canvas.findByText("Mixed Git settings"));
		await expect(
			canvas.getByText("Quinn Ellis <quinn@example.invalid>"),
		).toBeVisible();
	},
};
export const Checking: Story = {
	beforeEach: () => showIdentity(id, { pending: "read" }),
	play: async ({ canvas }) => {
		await expectFullyVisible(canvas.getByText("Reading commit identity"));
		await expect(canvas.getByRole("status")).toHaveTextContent(
			"Reading commit identity",
		);
		await expect(canvas.getByRole("button", { name: edit })).toBeDisabled();
	},
};
export const Disabled: Story = {
	args: { disabled: true },
	beforeEach: () => showIdentity(id),
	play: async ({ canvas }) => {
		await expectFullyVisible(await canvas.findByText("This repository"));
		await expect(canvas.getByRole("button", { name: edit })).toBeDisabled();
	},
};
export const Saving: Story = {
	beforeEach: () => showIdentity(id, { pending: "save" }),
	play: async ({ canvas, canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await canvas.findByText("This repository"));
		await userEvent.click(canvas.getByRole("button", { name: edit }));
		const panel = await body.findByRole("dialog");
		await expectFullyVisible(panel);
		const form = within(panel);
		const save = form.getByRole("button", { name: "Save for this repository" });
		await expectFullyVisible(save);
		await userEvent.click(save);
		await waitFor(() =>
			expect(form.getByRole("status")).toHaveTextContent(
				"Saving commit identity",
			),
		);
		await expect(save).toBeDisabled();
		for (const field of ["Name", "Email"]) {
			const input = form.getByRole("textbox", { name: field });
			await expect(input).toBeDisabled();
			await expect(input).toHaveAccessibleDescription("Repository");
		}
		for (const source of form.getAllByText("Repository")) {
			await expectFullyVisible(source);
		}
		await userEvent.keyboard("{Escape}");
		await expect(panel).toBeVisible();
	},
};
