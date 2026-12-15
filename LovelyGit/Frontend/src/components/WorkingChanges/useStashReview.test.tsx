// @vitest-environment jsdom
import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { StashAction } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { clearRepositoryRefsCache } from "@/lib/repositoryRefsCache";
import { toast } from "@/lib/toast";
import { deferred } from "@/test/remoteSync";
import { useStashDialog } from "./useStashDialog";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/toast", () => ({
	toast: {
		success: vi.fn(),
		error: vi.fn(),
		loading: vi.fn(() => "id"),
		dismiss: vi.fn(),
	},
}));
const send = vi.mocked(sendRequestWithResponse);
const original = {
	commitHash: "c".repeat(40),
	selector: "stash@{0}",
	message: "Previous work",
	createdAtUnixSeconds: null,
};
const replacement = {
	...original,
	commitHash: "d".repeat(40),
	message: "New work",
};
const moved = { ...original, selector: "stash@{1}" };
const stale = { selectionChanged: true, stashes: null };
const fresh = { selectionChanged: false, stashes: [replacement] };

describe("reviewing saved stashes", () => {
	beforeEach(() => {
		clearRepositoryRefsCache();
		vi.clearAllMocks();
		send.mockReset();
	});

	it.each([
		StashAction.Drop,
		StashAction.Apply,
		StashAction.Pop,
		StashAction.Branch,
	])("rejects a changed selection for %s and refreshes without replaying", async (action) => {
		const changed = vi.fn();
		send
			.mockResolvedValueOnce({ stashes: [original] })
			.mockResolvedValueOnce(stale)
			.mockResolvedValueOnce({ stashes: [replacement, moved] });
		const { result } = renderHook(() => useStashDialog("repo", changed));
		act(() => result.current.setOpen(true));
		await waitFor(() => expect(result.current.stashes).toEqual([original]));
		act(() => {
			if (action === StashAction.Drop) result.current.setDropTarget(original);
			if (action === StashAction.Branch)
				result.current.setBranchTarget(original);
		});
		await act(() => result.current.runAction(action, original, "recover"));
		expect(send).toHaveBeenNthCalledWith(
			2,
			expect.objectContaining({
				commandType: "ManageStash",
				arguments: expect.objectContaining({
					action,
					expectedCommitHash: original.commitHash,
					selector: original.selector,
				}),
			}),
			expect.any(Object),
		);
		expect(result.current.stashes).toEqual([replacement, moved]);
		expect(result.current.notice).toContain("stash list changed");
		expect(result.current.dropTarget).toBeNull();
		expect(result.current.branchTarget).toBeNull();
		expect(result.current.busyAction).toBeNull();
		expect(changed).not.toHaveBeenCalled();
		expect(toast.success).not.toHaveBeenCalled();
		expect(send).toHaveBeenCalledTimes(3);
		send.mockResolvedValueOnce(fresh);
		await act(() => result.current.runAction(action, moved, "recover"));
		expect(send).toHaveBeenLastCalledWith(
			expect.objectContaining({
				arguments: expect.objectContaining({
					selector: moved.selector,
					expectedCommitHash: moved.commitHash,
				}),
			}),
			expect.any(Object),
		);
		expect(changed).toHaveBeenCalledOnce();
		expect(result.current.notice).toBeNull();
	});

	it("clears ambiguous slots after timeout until the user reloads", async () => {
		send
			.mockResolvedValueOnce({ stashes: [original] })
			.mockRejectedValueOnce(
				new Error("Timed out waiting for 'ManageStash' response."),
			)
			.mockResolvedValueOnce({ stashes: [replacement] });
		const { result } = renderHook(() => useStashDialog("repo", vi.fn()));
		act(() => result.current.setOpen(true));
		await waitFor(() => expect(result.current.stashes).toEqual([original]));
		act(() => result.current.setDropTarget(original));
		await act(() => result.current.runAction(StashAction.Drop, original));
		expect(result.current.stashes).toEqual([]);
		expect(result.current.dropTarget).toBeNull();
		expect(result.current.loadError).toContain("may still be running");
		await act(() => result.current.reload());
		expect(result.current.stashes).toEqual([replacement]);
		expect(result.current.loadError).toBeNull();
	});

	it("never reuses old selectors when the post-pop snapshot is unavailable", async () => {
		send
			.mockResolvedValueOnce({ stashes: [replacement, moved] })
			.mockResolvedValueOnce({ selectionChanged: false, stashes: null })
			.mockRejectedValueOnce(new Error("Offline"))
			.mockResolvedValueOnce({ stashes: [original] });
		const changed = vi.fn();
		const { result } = renderHook(() => useStashDialog("repo", changed));
		act(() => result.current.setOpen(true));
		await waitFor(() => expect(result.current.stashes).toHaveLength(2));
		await act(() => result.current.runAction(StashAction.Pop, replacement));
		expect(result.current.stashes).toHaveLength(0);
		expect(result.current.loadError).toBe("Offline");
		expect(changed).toHaveBeenCalledOnce();
		await act(() => result.current.reload());
		expect(result.current.stashes).toEqual([original]);
	});

	it("isolates delayed responses and prevents duplicate submissions", async () => {
		const pending = deferred<typeof fresh>();
		const changed = vi.fn();
		send.mockReturnValueOnce(pending.promise);
		const { result, rerender } = renderHook(
			(id: string) => useStashDialog(id, changed),
			{ initialProps: "first" },
		);
		let action!: Promise<void>;
		act(() => {
			action = result.current.runAction(StashAction.Drop, original);
			void result.current.runAction(StashAction.Drop, original);
		});
		await waitFor(() => expect(send).toHaveBeenCalledOnce());
		rerender("second");
		await act(async () => {
			pending.resolve(fresh);
			await action;
		});
		expect(changed).not.toHaveBeenCalled();
		expect(result.current.stashes).toEqual([]);
		expect(result.current.busyAction).toBeNull();
	});

	it("reports a completed delete separately from a failed workspace refresh", async () => {
		send.mockResolvedValueOnce(fresh);
		const { result } = renderHook(() =>
			useStashDialog(
				"repo",
				vi.fn().mockRejectedValue(new Error("Refresh failed")),
			),
		);
		await act(() => result.current.runAction(StashAction.Drop, original));
		expect(toast.success).toHaveBeenCalledWith("Delete stash complete", {
			id: "id",
		});
		expect(toast.error).not.toHaveBeenCalled();
		expect(result.current.notice).toContain("refresh");
		expect(result.current.stashes).toEqual([replacement]);
	});
	it("guards restored hashes in the action handler until the dialog reopens", async () => {
		const changed = vi.fn().mockRejectedValue(new Error("workspace offline"));
		const warning = "The stash was already applied.";
		send
			.mockResolvedValueOnce({ stashes: [original] })
			.mockResolvedValueOnce({
				...stale,
				selectionChanged: false,
				appliedWarning: warning,
			})
			.mockResolvedValueOnce({ stashes: [replacement, moved] });
		const { result } = renderHook(() => useStashDialog("repo", changed));
		act(() => result.current.setOpen(true));
		await waitFor(() => expect(result.current.stashes).toEqual([original]));
		await act(() => result.current.runAction(StashAction.Pop, original));
		expect(result.current.recovery?.warning).toEqual(warning);
		expect(changed).toHaveBeenCalledOnce();
		expect(toast.success).not.toHaveBeenCalled();
		await act(() => result.current.runAction(StashAction.Create));
		await act(() => result.current.reload());
		for (const action of [
			StashAction.Apply,
			StashAction.Pop,
			StashAction.Branch,
		]) {
			await act(() => result.current.runAction(action, moved));
		}
		expect(send).toHaveBeenCalledTimes(3);
		expect(result.current.applied.has(moved.commitHash)).toBe(true);
		act(() => result.current.setOpen(false));
		act(() => result.current.setOpen(true));
		await waitFor(() => expect(result.current.isLoading).toBe(false));
		expect(result.current.applied.size).toBe(0);
		expect(result.current.recovery).toBeNull();
	});

	it("never shows an old checkout’s recovery state on the next tab", async () => {
		const changed = vi.fn();
		const pending = deferred<typeof fresh & { appliedWarning: string }>();
		send.mockReturnValueOnce(pending.promise);
		const { result, rerender } = renderHook(
			(id: string) => useStashDialog(id, changed),
			{ initialProps: "first" },
		);
		let action!: Promise<void>;
		act(() => {
			action = result.current.runAction(StashAction.Pop, original);
		});
		await waitFor(() => expect(send).toHaveBeenCalledOnce());
		rerender("second");
		await act(async () => {
			pending.resolve({ ...fresh, appliedWarning: "Already applied." });
			await action;
		});
		expect(result.current.applied.size).toBe(0);
		expect(result.current.recovery).toBeNull();
		expect(changed).not.toHaveBeenCalled();
		expect(toast.error).not.toHaveBeenCalled();
	});
});
