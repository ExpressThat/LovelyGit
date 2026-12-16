// @vitest-environment jsdom
// Compile the real lazy panel during collection, outside the interaction timer.
import "./SubmoduleManagerContent";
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
import type { GitSubmodule } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { getToastSnapshot, resetToastsForTests } from "@/lib/toast";
import { deferred } from "@/test/remoteSync";
import { SubmoduleManager } from "./SubmoduleManager";
import { useSubmoduleManager } from "./useSubmoduleManager";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
const send = vi.mocked(sendRequestWithResponse);
const library: GitSubmodule = {
	name: "library",
	path: "deps/library",
	url: "../library.git",
	branch: null,
	expectedCommit: "abc1234".padEnd(40, "0"),
	currentCommit: "abc1234".padEnd(40, "0"),
	state: "Current",
	reviewId: "reviewed-checkout",
};
beforeEach(() => {
	send.mockReset();
});
afterEach(resetToastsForTests);

it("rejects duplicate actions and clears a stale visit even after switching back", async () => {
	const pending = deferred<undefined>();
	send.mockResolvedValueOnce([library]).mockReturnValueOnce(pending.promise);
	const { result, rerender } = renderHook(
		(id: string) => useSubmoduleManager(id),
		{ initialProps: "A" },
	);
	await act(() => result.current.load());
	send.mockClear();
	const old = result.current;
	let first!: Promise<unknown>;
	act(() => {
		first = old.run(library.path, "Update");
		void old.run(library.path, "Update");
		void old.load();
	});
	expect(send).toHaveBeenCalledTimes(1);
	rerender("B");
	expect(result.current.busyPath).toBeNull();
	rerender("A");
	await act(async () => {
		await old.run(library.path, "Synchronize");
		pending.resolve(undefined);
		await first;
	});
	expect(send).toHaveBeenCalledTimes(1);
	expect(result.current.submodules).toEqual([]);
	expect(getToastSnapshot()).toEqual([]);
});

it("does not show rows or dismiss a pending read in a newer tab", async () => {
	const old = deferred<GitSubmodule[]>();
	const current = deferred<GitSubmodule[]>();
	send.mockReturnValueOnce(old.promise).mockReturnValueOnce(current.promise);
	const { result, rerender } = renderHook(
		(id: string) => useSubmoduleManager(id),
		{ initialProps: "A" },
	);
	act(() => {
		void result.current.load();
	});
	rerender("B");
	act(() => {
		void result.current.load();
	});
	await act(async () => old.resolve([library]));
	expect(result.current.submodules).toEqual([]);
	expect(result.current.isLoading).toBe(true);
	await act(async () => current.resolve([]));
	expect(result.current.isLoading).toBe(false);
});

it("requires a refresh after a timeout instead of automatically resending a removal", async () => {
	send
		.mockResolvedValueOnce([library])
		.mockRejectedValueOnce(
			new Error("Timed out waiting for 'ManageSubmodule'"),
		);
	const { result } = renderHook(() => useSubmoduleManager("A"));
	await act(() => result.current.load());
	await act(async () => {
		await result.current.run(library.path, "Deinitialize", library.reviewId);
	});
	expect(result.current.error).toMatch(/still be running/i);
	expect(result.current.submodules).toEqual([]);
	await act(async () => {
		await result.current.run(library.path, "Deinitialize", library.reviewId);
	});
	expect(send).toHaveBeenCalledTimes(2);
});

async function openPanel() {
	const user = userEvent.setup();
	const view = render(<SubmoduleManager repositoryId="A" />);
	await user.click(screen.getByRole("button", { name: "Manage submodules" }));
	const button = await screen.findByRole("button", {
		name: "Deinitialize library",
	});
	return { user, button, view };
}

it("shows the exact target, supports cancel and restores focus, then keeps a refusal retryable", async () => {
	const pending = deferred<undefined>();
	send
		.mockResolvedValueOnce([library])
		.mockReturnValueOnce(pending.promise)
		.mockResolvedValueOnce(undefined)
		.mockResolvedValueOnce([
			{
				...library,
				state: "Uninitialized",
				reviewId: null,
				currentCommit: null,
			},
		]);
	const { user, button } = await openPanel();
	await user.click(button);
	const prompt = within(await screen.findByRole("alertdialog"));
	expect(prompt.getByText(library.path)).toBeVisible();
	expect(prompt.getByText(/abc1234/)).toBeVisible();
	await waitFor(() =>
		expect(prompt.getByRole("button", { name: "Cancel" })).toHaveFocus(),
	);
	await user.keyboard("{Escape}");
	await waitFor(() => expect(button).toHaveFocus());
	expect(send).toHaveBeenCalledOnce();
	await user.click(button);
	const dialog = within(await screen.findByRole("alertdialog"));
	const confirm = dialog.getByRole("button", { name: "Deinitialize" });
	await user.click(confirm);
	expect(confirm).toBeDisabled();
	expect(dialog.getByRole("button", { name: "Cancel" })).toBeDisabled();
	await user.keyboard("{Escape}");
	expect(screen.getByRole("alertdialog")).toBeVisible();
	expect(send).toHaveBeenLastCalledWith(
		{
			commandType: "ManageSubmodule",
			arguments: {
				repositoryId: "A",
				path: library.path,
				action: "Deinitialize",
				expectedReviewId: library.reviewId,
			},
		},
		{ timeoutMs: 120000 },
	);
	await act(async () => pending.reject(new Error("Save local files first.")));
	expect(await dialog.findByRole("alert")).toHaveTextContent(
		"Save local files first.",
	);
	expect(confirm).toBeEnabled();
	await user.click(confirm);
	expect(
		await screen.findByRole("button", { name: "Initialize" }),
	).toBeEnabled();
	expect(screen.queryByRole("alertdialog")).toBeNull();
	expect(send).toHaveBeenCalledTimes(4);
});

it("closes an open confirmation if the parent tab changes", async () => {
	send.mockResolvedValueOnce([library]);
	const { user, button, view } = await openPanel();
	await user.click(button);
	await screen.findByRole("alertdialog");
	view.rerender(<SubmoduleManager repositoryId="B" />);
	await waitFor(() => expect(screen.queryByRole("alertdialog")).toBeNull());
	expect(screen.queryByRole("dialog")).toBeNull();
	expect(send).toHaveBeenCalledOnce();
});

it("accounts for completed work if the refresh fails and only repeats the read", async () => {
	send
		.mockResolvedValueOnce([library])
		.mockResolvedValueOnce(undefined)
		.mockRejectedValueOnce(new Error("Drive offline"))
		.mockResolvedValueOnce([]);
	const { user } = await openPanel();
	await user.click(screen.getByRole("button", { name: "Update" }));
	expect(await screen.findByRole("alert")).toHaveTextContent(
		/updated.*Drive offline/i,
	);
	expect(screen.queryByRole("button", { name: "Update" })).toBeNull();
	await user.click(screen.getByRole("button", { name: "Refresh" }));
	expect(
		await screen.findByText("No submodules are configured."),
	).toBeVisible();
	expect(
		send.mock.calls.filter(
			([request]) => request.commandType === "ManageSubmodule",
		),
	).toHaveLength(1);
});

it("filters a large set by path or revision and does not allow stale rows during refresh", async () => {
	const rows = Array.from({ length: 500 }, (_, i) => ({
		...library,
		name: `ui-${i}`,
		path: `packages/${i}`,
	}));
	send
		.mockResolvedValueOnce([
			...rows,
			{ ...library, currentCommit: "cef4012".padEnd(40, "1") },
		])
		.mockRejectedValueOnce(new Error("Offline"));
	const user = userEvent.setup();
	render(<SubmoduleManager repositoryId="A" />);
	await user.click(screen.getByRole("button", { name: "Manage submodules" }));
	const input = await screen.findByRole("searchbox", {
		name: "Filter submodules",
	});
	await screen.findByText("ui-0");
	fireEvent.change(input, { target: { value: "PACKAGES/499" } });
	expect(screen.getByText("ui-499")).toBeVisible();
	expect(screen.getAllByRole("article")).toHaveLength(1);
	fireEvent.change(input, { target: { value: "cef4012" } });
	expect(screen.getByText("library")).toBeVisible();
	await user.click(screen.getByRole("button", { name: "Refresh" }));
	expect(await screen.findByRole("alert")).toHaveTextContent("Offline");
	expect(screen.queryByRole("article")).toBeNull();
});
