// @vitest-environment jsdom
import "./LfsManagerContent";
import {
	act,
	fireEvent,
	render,
	renderHook,
	screen,
	waitFor,
	within,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import type { LfsRepositoryState } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { getToastSnapshot, resetToastsForTests } from "@/lib/toast";
import { deferred } from "@/test/remoteSync";
import { LfsManager } from "./LfsManager";
import { useLfsManager } from "./useLfsManager";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
const send = vi.mocked(sendRequestWithResponse);
const state: LfsRepositoryState = {
	isAvailable: true,
	isInitialized: true,
	hasTrackedPatterns: true,
	trackedPatterns: ["*.asset"],
};
beforeEach(() => {
	send.mockReset();
});
afterEach(resetToastsForTests);

async function open() {
	const user = userEvent.setup();
	const view = render(<LfsManager repositoryId="A" />);
	const trigger = screen.getByRole("button", { name: "Manage Git LFS" });
	await user.click(trigger);
	await screen.findByText("*.asset");
	return { view, user, trigger };
}

it("discards an open prune review when the tab changes, including a return to the original tab", async () => {
	send.mockResolvedValue(state);
	const { user, view } = await open();
	await user.click(screen.getByRole("button", { name: "Prune cache" }));
	await screen.findByRole("alertdialog");
	view.rerender(<LfsManager repositoryId="B" />);
	await waitFor(() => expect(screen.queryByRole("alertdialog")).toBeNull());
	view.rerender(<LfsManager repositoryId="A" />);
	expect(screen.queryByRole("dialog")).toBeNull();
	expect(send).toHaveBeenCalledTimes(1);
});

it("accepts WebView input events when the host has already updated the value", async () => {
	send.mockResolvedValue(state);
	await open();
	const pattern = screen.getByRole("textbox", {
		name: "LFS path pattern",
	}) as HTMLInputElement;
	pattern.value = "*.pdf";
	fireEvent.input(pattern);
	expect(screen.getByRole("button", { name: "Track pattern" })).toBeEnabled();
	const search = screen.getByRole("searchbox", {
		name: "Filter tracked patterns",
	}) as HTMLInputElement;
	search.value = "no-such-pattern";
	fireEvent.input(search);
	expect(screen.getByText("No matching patterns.")).toBeVisible();
	expect(send).toHaveBeenCalledOnce();
});

it("prevents duplicate writes and ignores late successes and stale callbacks", async () => {
	const pending = deferred<LfsRepositoryState>();
	send.mockResolvedValueOnce(state).mockReturnValueOnce(pending.promise);
	const { result, rerender } = renderHook((id: string) => useLfsManager(id), {
		initialProps: "A",
	});
	await act(() => result.current.load());
	const old = result.current;
	let first!: Promise<boolean>;
	act(() => {
		first = old.run("Prune");
		void old.run("Prune");
		void old.load();
	});
	expect(send).toHaveBeenCalledTimes(2);
	rerender("B");
	expect(result.current.busyAction).toBeNull();
	rerender("A");
	await act(async () => {
		await old.run("Pull");
		pending.resolve(state);
		expect(await first).toBe(false);
	});
	expect(result.current.state).toBeNull();
	expect(send).toHaveBeenCalledTimes(2);
	expect(getToastSnapshot()).toEqual([]);
});

it("ignores late reads after a tab switch and failed commands after dismissal", async () => {
	const prior = deferred<LfsRepositoryState>();
	const pending = deferred<LfsRepositoryState>();
	send
		.mockReturnValueOnce(prior.promise)
		.mockResolvedValueOnce({ ...state, trackedPatterns: ["*.png"] })
		.mockReturnValueOnce(pending.promise);
	const { result, rerender, unmount } = renderHook(
		(id: string) => useLfsManager(id),
		{ initialProps: "A" },
	);
	act(() => {
		void result.current.load();
	});
	rerender("B");
	await act(() => result.current.load());
	await act(async () => prior.resolve(state));
	expect(result.current.state?.trackedPatterns).toEqual(["*.png"]);
	act(() => {
		void result.current.run("Fetch");
	});
	unmount();
	await act(async () => pending.reject(new Error("old request")));
	expect(getToastSnapshot()).toEqual([]);
});

it("protects the pending confirmation and requires a fresh read after a timeout", async () => {
	const pending = deferred<LfsRepositoryState>();
	send
		.mockResolvedValueOnce(state)
		.mockReturnValueOnce(pending.promise)
		.mockResolvedValueOnce(state);
	const { user, trigger } = await open();
	const prune = screen.getByRole("button", { name: "Prune cache" });
	await user.click(prune);
	const review = within(await screen.findByRole("alertdialog"));
	await waitFor(() =>
		expect(review.getByRole("button", { name: "Cancel" })).toHaveFocus(),
	);
	await user.keyboard("{Escape}");
	await waitFor(() => expect(prune).toHaveFocus());
	expect(send).toHaveBeenCalledOnce();
	await user.click(prune);
	const next = within(await screen.findByRole("alertdialog"));
	await user.click(next.getByRole("button", { name: "Prune cache" }));
	expect(next.getByRole("button", { name: "Cancel" })).toBeDisabled();
	await user.keyboard("{Escape}");
	expect(screen.getByRole("alertdialog")).toBeVisible();
	await act(async () =>
		pending.reject(new Error("Timed out waiting for 'ManageGitLfs'")),
	);
	expect(await screen.findByRole("alert")).toHaveTextContent(
		/still be running/i,
	);
	expect(screen.queryByRole("button", { name: "Prune cache" })).toBeNull();
	await user.click(screen.getByRole("button", { name: "Refresh" }));
	await waitFor(() => expect(screen.getByText("*.asset")).toBeVisible());
	expect(send.mock.calls.map(([cmd]) => cmd.commandType)).toEqual([
		"GetGitLfsState",
		"ManageGitLfs",
		"GetGitLfsState",
	]);
	await user.keyboard("{Escape}");
	await waitFor(() => expect(trigger).toHaveFocus());
});

it("filters large lists without another request and hides stale actions on a failed refresh", async () => {
	send
		.mockResolvedValueOnce({
			...state,
			trackedPatterns: [
				...Array.from({ length: 9999 }, (_, i) => `images/${i}/**`),
				"*.asset",
			],
		})
		.mockRejectedValueOnce(new Error("Drive unavailable"))
		.mockResolvedValueOnce({ ...state, isAvailable: false });
	const user = userEvent.setup();
	render(<LfsManager repositoryId="A" />);
	await user.click(screen.getByRole("button", { name: "Manage Git LFS" }));
	const input = await screen.findByRole("searchbox", {
		name: "Filter tracked patterns",
	});
	expect(screen.getByRole("status")).toHaveTextContent(/first 10,000/i);
	fireEvent.change(input, { target: { value: "ASSET" } });
	await waitFor(() => expect(screen.getByText("*.asset")).toBeVisible());
	expect(screen.getAllByRole("article")).toHaveLength(1);
	expect(send).toHaveBeenCalledOnce();
	await user.click(screen.getByRole("button", { name: "Refresh" }));
	expect(await screen.findByRole("alert")).toHaveTextContent(
		"Drive unavailable",
	);
	expect(screen.queryByRole("article")).toBeNull();
	await user.click(screen.getByRole("button", { name: "Refresh" }));
	expect(
		await screen.findByRole("button", {
			name: "Stop tracking *.asset with Git LFS",
		}),
	).toBeDisabled();
});
