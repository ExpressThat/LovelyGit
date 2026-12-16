// @vitest-environment jsdom
import "./CommitIdentityDialog";
import {
	act,
	fireEvent,
	render,
	screen,
	waitFor,
	within,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import type { GitCommitIdentity } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { getToastSnapshot, resetToastsForTests } from "@/lib/toast";
import { deferred } from "@/test/remoteSync";
import { CommitIdentityControl } from "./CommitIdentityControl";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
const send = vi.mocked(sendRequestWithResponse);
const first: GitCommitIdentity = {
	name: "Sam",
	email: "sam@example.test",
	nameSource: "Repository",
	emailSource: "Repository",
	isComplete: true,
	hasRepositoryOverride: true,
};
const other: GitCommitIdentity = {
	...first,
	name: "Lee",
	email: "lee@example.test",
	nameSource: "Worktree",
	emailSource: "Environment",
};
const save = "Save for this repository";
const edit = "Edit commit identity";
const button = (name: string) => screen.getByRole("button", { name });
const control = (repositoryId: string) => (
	<CommitIdentityControl disabled={false} repositoryId={repositoryId} />
);
beforeEach(() => {
	send.mockReset();
});
afterEach(resetToastsForTests);
async function open() {
	const user = userEvent.setup();
	const view = render(control("A"));
	await waitFor(() => expect(button(edit)).toBeEnabled());
	const trigger = button(edit);
	await user.click(trigger);
	const dialog = within(await screen.findByRole("dialog"));
	return { user, view, trigger, dialog };
}

it("discards an unsubmitted edit on leaving its repository", async () => {
	send
		.mockResolvedValueOnce(first)
		.mockResolvedValueOnce(other)
		.mockResolvedValueOnce(first);
	const { user, view } = await open();
	await user.type(screen.getByLabelText("Name"), " draft");
	view.rerender(control("B"));
	await screen.findByText("Lee <lee@example.test>");
	expect(screen.queryByRole("dialog")).toBeNull();
	view.rerender(control("A"));
	await screen.findByText("Sam <sam@example.test>");
	expect(screen.queryByRole("dialog")).toBeNull();
	await user.click(button(edit));
	expect(await screen.findByLabelText("Name")).toHaveValue("Sam");
	expect(
		send.mock.calls.every(([c]) => c.commandType === "GetCommitIdentity"),
	).toBe(true);
});

it.each([
	"success",
	"failure",
])("ignores a stale save %s while the next editor is open", async (kind) => {
	const pending = deferred<GitCommitIdentity>();
	send
		.mockResolvedValueOnce(first)
		.mockReturnValueOnce(pending.promise)
		.mockResolvedValueOnce(other);
	const { user, view } = await open();
	await user.click(button(save));
	view.rerender(control("B"));
	await screen.findByText("Lee <lee@example.test>");
	await waitFor(() => expect(button(edit)).toBeEnabled());
	await user.click(button(edit));
	const name = await screen.findByLabelText("Name");
	await user.type(name, " draft");
	await act(async () => {
		if (kind === "failure") pending.reject(new Error("stale error"));
		else pending.resolve(first);
	});
	expect(name).toHaveValue("Lee draft");
	expect(screen.getByRole("dialog")).toBeVisible();
	expect(screen.queryByRole("alert")).toBeNull();
	expect(getToastSnapshot()).toEqual([]);
	await user.keyboard("{Escape}");
	expect(screen.getByText("Lee <lee@example.test>")).toBeVisible();
});

it("offers only a read after a failed load and labels the effective sources", async () => {
	const reload = deferred<GitCommitIdentity>();
	send
		.mockRejectedValueOnce(new Error("Drive offline"))
		.mockReturnValueOnce(reload.promise);
	const { user, dialog } = await open();
	expect(dialog.getByRole("alert")).toHaveTextContent("Drive offline");
	expect(dialog.queryByRole("textbox")).toBeNull();
	const retry = dialog.getByRole("button", { name: "Reload identity" });
	await waitFor(() => expect(retry).toHaveFocus());
	await user.keyboard("{Enter}");
	expect(dialog.getByRole("status")).toHaveTextContent(
		"Reading commit identity",
	);
	expect(
		dialog.getByRole("heading", { name: "Commit identity" }),
	).toHaveFocus();
	await act(async () => reload.resolve(other));
	const name = await screen.findByLabelText<HTMLInputElement>("Name");
	await waitFor(() => expect(name).toHaveFocus());
	expect(name).toHaveValue(other.name);
	expect(name.selectionStart).toBe(0);
	expect(name.selectionEnd).toBe(0);
	expect(name).toHaveAccessibleDescription(/worktree/i);
	expect(screen.getByLabelText("Email")).toHaveAccessibleDescription(
		/environment/i,
	);
	expect(send.mock.calls.map(([c]) => c.commandType)).toEqual([
		"GetCommitIdentity",
		"GetCommitIdentity",
	]);
});

it("locks the editor until the clear finishes and keeps the draft and prior summary after refusal", async () => {
	const pending = deferred<GitCommitIdentity>();
	send.mockResolvedValueOnce(first).mockReturnValueOnce(pending.promise);
	const { user, trigger, dialog } = await open();
	const name = screen.getByLabelText("Name");
	await user.type(name, " review");
	await user.click(button("Use Git defaults"));
	expect(dialog.getByRole("status")).toHaveTextContent(/defaults/i);
	expect(name).toBeDisabled();
	expect(button(save)).toBeDisabled();
	expect(dialog.queryByRole("button", { name: "Close" })).toBeNull();
	await user.keyboard("{Escape}");
	expect(screen.getByRole("dialog")).toBeVisible();
	await act(async () =>
		pending.reject(new Error("Git config.lock already exists")),
	);
	expect(dialog.getByRole("alert")).toHaveTextContent("config.lock");
	expect(name).toHaveValue("Sam review");
	await user.keyboard("{Escape}");
	await waitFor(() => expect(trigger).toHaveFocus());
	expect(
		screen.getByRole("status", { name: "Commit identity" }),
	).toHaveTextContent("Sam <sam@example.test>");
	expect(screen.getByText("Sam <sam@example.test>")).toBeVisible();
	expect(screen.queryByText("Commit identity unavailable")).toBeNull();
	await user.click(trigger);
	expect(screen.queryByRole("alert")).toBeNull();
});

it.each([
	"Timed out waiting for 'ManageCommitIdentity' response.",
	"Git may have changed the original checkout.",
	"The effective identity changed after saving. Refresh before committing.",
])("blocks repeated writes after %s", async (message) => {
	send
		.mockResolvedValueOnce(first)
		.mockRejectedValueOnce(new Error(message))
		.mockResolvedValueOnce(other);
	const { user, dialog } = await open();
	await user.click(button(save));
	expect(await dialog.findByRole("alert")).toHaveTextContent(/reload|refresh/i);
	expect(dialog.queryByRole("textbox")).toBeNull();
	await user.click(button("Reload identity"));
	expect(await screen.findByLabelText("Name")).toHaveValue("Lee");
	expect(send.mock.calls.map(([c]) => c.commandType)).toEqual([
		"GetCommitIdentity",
		"ManageCommitIdentity",
		"GetCommitIdentity",
	]);
});

it("returns validation focus to Email and removes the linked alert as the user corrects it", async () => {
	const error = "Enter a valid commit email address.";
	send
		.mockResolvedValueOnce(first)
		.mockRejectedValueOnce(new Error(`${error} (Parameter 'value')`))
		.mockResolvedValueOnce({ ...first, email: "new@example.test" });
	const { user, trigger, dialog } = await open();
	const email = dialog.getByRole("textbox", { name: "Email" });
	await user.clear(email);
	await user.type(email, "bad{Enter}");
	await waitFor(() => expect(email).toHaveFocus());
	expect(email).toHaveAccessibleErrorMessage(error);
	expect(dialog.getByRole("textbox", { name: "Name" })).toHaveValue("Sam");
	await user.clear(email);
	expect(dialog.queryByRole("alert")).toBeNull();
	expect(email).not.toHaveAttribute("aria-errormessage");
	await user.type(email, "new@example.test{Enter}");
	await waitFor(() => expect(trigger).toHaveFocus());
	await waitFor(() =>
		expect(screen.getByText("Sam <new@example.test>")).toBeVisible(),
	);
});

it("submits the value supplied by a WebView input event", async () => {
	send.mockResolvedValueOnce(first).mockResolvedValueOnce(other);
	const { user, dialog } = await open();
	const name = dialog.getByRole<HTMLInputElement>("textbox", { name: "Name" });
	name.value = "Lee";
	fireEvent.input(name);
	const email = dialog.getByRole<HTMLInputElement>("textbox", {
		name: "Email",
	});
	email.value = "lee@example.test";
	fireEvent.input(email);
	await user.click(button(save));
	expect(send.mock.calls.at(-1)?.[0].arguments).toEqual({
		repositoryId: "A",
		name: "Lee",
		email: "lee@example.test",
		clearRepositoryOverride: false,
	});
});

it("retains focus without allowing a second edit during the post-save refresh", async () => {
	send.mockResolvedValueOnce(first).mockResolvedValueOnce(other);
	const { user, trigger, view } = await open();
	await user.click(button(save));
	await waitFor(() => expect(trigger).toHaveFocus());
	view.rerender(<CommitIdentityControl disabled repositoryId="A" />);
	expect(trigger).toHaveAttribute("aria-disabled", "true");
	expect(trigger).toHaveFocus();
	await user.keyboard("{Enter} ");
	expect(screen.queryByRole("dialog")).toBeNull();
	expect(send).toHaveBeenCalledTimes(2);
	view.rerender(control("A"));
	expect(trigger).toHaveFocus();
	await user.keyboard("{Enter}");
	expect(await screen.findByLabelText("Name")).toHaveValue("Lee");
});
