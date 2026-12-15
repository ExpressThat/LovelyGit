// @vitest-environment jsdom

import { act, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, expect, it, vi } from "vitest";
import {
	commitDraftSubmission,
	editCommitDraft,
	forgetCommitDraft,
	getCommitDraft,
} from "@/lib/commitDrafts";
import {
	RepositoryProvider,
	useRepositoryContext,
} from "@/lib/repositoryContext";
import { deferred } from "@/test/remoteSync";
import { Tabs } from "./Tabs";

const state = vi.hoisted(() => ({
	remove: vi.fn(),
	removeError: vi.fn(),
	selection: "a",
}));
const repositories = ["a", "b", "c"].map((id) => ({
	id,
	name: `Project ${id}`,
	path: `Z:/${id}`,
}));
vi.mock("@/lib/commands", () => ({
	sendRequestWithResponse: ({ commandType }: { commandType: string }) =>
		commandType === "KnownGitRepositorys"
			? { repositories }
			: state.remove(commandType),
}));
vi.mock("@/lib/settings/settingsStore", () => ({
	getSetting: () => state.selection,
	initSettingsStore: async () => {},
	setSetting: async (_key: string, value: string) => {
		state.selection = value;
	},
	useSetting: () => state.selection,
}));

function Probe() {
	const { closeRepository } = useRepositoryContext();
	return (
		<button
			type="button"
			onClick={() =>
				void closeRepository("b").catch((error) => {
					state.removeError(error.message);
				})
			}
		>
			Unconfirmed
		</button>
	);
}

const close = () => screen.getByRole("button", { name: "Close Project b tab" });
const select = (id: string) =>
	screen.getByRole("button", { name: `Project ${id}` });
const confirm = () => screen.getByRole("button", { name: /Discard draft/ });
async function setup() {
	const user = userEvent.setup();
	render(
		<RepositoryProvider>
			<Tabs />
			<Probe />
		</RepositoryProvider>,
	);
	await screen.findByTitle("Z:/b");
	return user;
}
beforeEach(() => {
	state.selection = "a";
	state.remove.mockReset().mockResolvedValue({});
	state.removeError.mockReset();
	forgetCommitDraft("b");
});

it("separates tab selection from keyboard close, keeps focus on cancellation and supports retry", async () => {
	const user = await setup();
	expect(select("b")).not.toContainElement(close());
	close().focus();
	await user.keyboard("{Enter}");
	const sure = screen.getByRole("button", { name: /Sure/ });
	expect(sure).toHaveFocus();
	expect(state.selection).toBe("a");
	await user.keyboard("{Escape}");
	expect(close()).toHaveFocus();
	expect(state.remove).not.toHaveBeenCalled();
	await user.keyboard(" ");
	state.remove.mockRejectedValueOnce(new Error("List locked"));
	await user.keyboard("{Enter}");
	expect(await screen.findByRole("alert")).toHaveTextContent("List locked");
	expect(close()).toBeEnabled();
	expect(state.selection).toBe("a");
	await user.click(close());
	await user.click(screen.getByRole("button", { name: /Sure/ }));
	await waitFor(() => expect(screen.queryByTitle("Z:/b")).toBeNull());
	expect(state.remove).toHaveBeenCalledTimes(2);
	expect(select("a")).toHaveFocus();
});

it.each([
	undefined,
	"a".repeat(40),
])("protects an unsent body or edited amend, including a failed removal (%s)", async (hash) => {
	editCommitDraft("b", { title: "", body: "Only copy" }, hash);
	const original = getCommitDraft("b");
	const user = await setup();
	await user.click(screen.getByText("Unconfirmed"));
	expect(state.removeError).toHaveBeenCalledWith(
		expect.stringMatching(/draft/i),
	);
	expect(state.remove).not.toHaveBeenCalled();
	await user.click(close());
	const dialog = await screen.findByRole("alertdialog");
	expect(dialog).toHaveTextContent(/unsent commit/i);
	expect(dialog).not.toHaveTextContent("Only copy");
	await waitFor(() =>
		expect(
			screen.getByRole("button", { name: "Keep repository" }),
		).toHaveFocus(),
	);
	await user.keyboard("{Escape}");
	await waitFor(() => expect(close()).toHaveFocus());
	expect(getCommitDraft("b")).toBe(original);
	expect(state.remove).not.toHaveBeenCalled();
	await user.click(close());
	state.remove.mockRejectedValueOnce(new Error("Database busy"));
	await user.click(confirm());
	expect(await screen.findByRole("alert")).toHaveTextContent("Database busy");
	expect(getCommitDraft("b").normal).toEqual(original.normal);
	expect(getCommitDraft("b").amend).toEqual(original.amend);
	await user.click(confirm());
	await waitFor(() => expect(screen.queryByTitle("Z:/b")).toBeNull());
	expect(getCommitDraft("b").normal.body).toBe("");
	expect(getCommitDraft("b").amend).toBeNull();
	expect(state.selection).toBe("a");
});

it("blocks all close requests during commit, including direct provider calls", async () => {
	editCommitDraft("b", { title: "In flight", body: "" });
	const commit = commitDraftSubmission("b", false);
	commit.setIsCommitting(true);
	const user = await setup();
	expect(screen.getByRole("button", { name: /committing/i })).toBeDisabled();
	await user.click(screen.getByText("Unconfirmed"));
	expect(state.removeError).toHaveBeenCalledWith(
		expect.stringMatching(/commit/i),
	);
	expect(state.remove).not.toHaveBeenCalled();
	expect(getCommitDraft("b").normal.title).toBe("In flight");
	act(() => commit.setIsCommitting(false));
	expect(close()).toBeEnabled();
});

it("keeps a later selection and rejects duplicate removal while the native call is pending", async () => {
	state.selection = "b";
	const pending = deferred<void>();
	state.remove.mockReturnValueOnce(pending.promise);
	const user = await setup();
	await user.click(close());
	await user.click(screen.getByRole("button", { name: /Sure/ }));
	await user.click(screen.getByText("Unconfirmed"));
	expect(state.removeError).toHaveBeenCalledWith(
		expect.stringMatching(/closing/i),
	);
	expect(state.remove).toHaveBeenCalledOnce();
	await user.click(select("c"));
	await act(async () => pending.resolve());
	await waitFor(() => expect(screen.queryByTitle("Z:/b")).toBeNull());
	expect(state.selection).toBe("c");
	expect(select("c")).toHaveFocus();
});

it("selects a remaining tab after closing the current repository", async () => {
	state.selection = "b";
	const user = await setup();
	await user.click(close());
	await user.click(screen.getByRole("button", { name: /Sure/ }));
	await waitFor(() => expect(screen.queryByTitle("Z:/b")).toBeNull());
	expect(state.selection).toBe("a");
	expect(select("a")).toHaveFocus();
});
