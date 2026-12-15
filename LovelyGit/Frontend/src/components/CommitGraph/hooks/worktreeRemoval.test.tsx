// @vitest-environment jsdom
import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import type { RepositoryWorktreeItem } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import {
	commitDraftSubmission,
	editCommitDraft,
	forgetCommitDraft,
	getCommitDraft,
} from "@/lib/commitDrafts";
import { getToastSnapshot, resetToastsForTests } from "@/lib/toast";
import { deferred } from "@/test/remoteSync";
import { useWorktreeMutations } from "./useWorktreeMutations";

const saved = { id: "linked", name: "Dock", path: "C:\\Lab\\Dock\\" };
const target: RepositoryWorktreeItem = {
	branchName: "feature/dock",
	isCurrent: false,
	detachedHead: null,
	isMain: false,
	isLocked: false,
	lockReason: "",
	path: "c:/Lab/Dock",
};
const removed = vi.fn();
const reconcileRepositoryRemoval = vi.fn((id: string) => forgetCommitDraft(id));
const repositories = [saved];
vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/repositoryContext", () => ({
	useRepositoryContext: () => ({ repositories, reconcileRepositoryRemoval }),
}));
const send = vi.mocked(sendRequestWithResponse);

function setup() {
	const hook = renderHook(
		(repositoryId: string) =>
			useWorktreeMutations({
				onRepositoryChanged: vi.fn(),
				onWorktreeLockChanged: vi.fn(),
				onWorktreeRemoved: removed,
				repositoryId,
			}),
		{ initialProps: "main" },
	);
	act(() => hook.result.current.manage("Remove", target));
	return hook;
}

beforeEach(() => {
	vi.clearAllMocks();
	send.mockReset().mockResolvedValue(saved);
	repositories.splice(0, repositories.length, saved);
});
afterEach(() => {
	forgetCommitDraft(saved.id);
	resetToastsForTests();
});

it("never interprets force as permission to discard a draft", async () => {
	editCommitDraft(saved.id, { title: "Do not lose", body: "" });
	const { result } = setup();
	await act(() => result.current.mutate("Remove", target, { force: true }));
	expect(send).not.toHaveBeenCalled();
	expect(result.current.removalError).toMatch(/draft/i);
	expect(result.current.removeTarget).toEqual(target);
	expect(removed).not.toHaveBeenCalled();
	expect(reconcileRepositoryRemoval).not.toHaveBeenCalled();
	expect(getCommitDraft(saved.id).normal.title).toBe("Do not lose");
});
it("rejects removal during a pending commit and accepts a fresh retry after it completes", async () => {
	const commit = commitDraftSubmission(saved.id, false);
	commit.setIsCommitting(true);
	const { result } = setup();
	await act(() => result.current.mutate("Remove", target, { force: true }));
	expect(send).not.toHaveBeenCalled();
	expect(result.current.removalError).toMatch(/commit/i);
	expect(removed).not.toHaveBeenCalled();
	expect(result.current.busyPath).toBeNull();
	act(() => commit.setIsCommitting(false));
	await act(() => result.current.mutate("Remove", target));
	expect(removed).toHaveBeenCalledWith(target.path);
	expect(result.current.removeTarget).toBeNull();
});
it("invalidates a discard if a newer draft is present and preserves it after native rejection", async () => {
	editCommitDraft(saved.id, { title: "Reviewed", body: "" });
	const old = getCommitDraft(saved.id);
	const { result } = setup();
	editCommitDraft(saved.id, { title: "Revised", body: "" });
	await act(() =>
		result.current.mutate("Remove", target, { confirmedDraft: old }),
	);
	expect(send).not.toHaveBeenCalled();
	expect(result.current.removalError).toMatch(/draft/i);
	const current = getCommitDraft(saved.id);
	send.mockRejectedValueOnce(new Error("Worktree contains changes"));
	await act(() =>
		result.current.mutate("Remove", target, { confirmedDraft: current }),
	);
	expect(result.current.removalError).toBe("Worktree contains changes");
	expect(getToastSnapshot()).toEqual([]);
	expect(getCommitDraft(saved.id)).toBe(current);
	expect(removed).not.toHaveBeenCalled();
	expect(reconcileRepositoryRemoval).not.toHaveBeenCalled();
	expect(result.current.busyPath).toBeNull();
	await act(() =>
		result.current.mutate("Remove", target, {
			force: true,
			confirmedDraft: current,
		}),
	);
	expect(send).toHaveBeenLastCalledWith(
		{
			commandType: "ManageWorktree",
			arguments: expect.objectContaining({
				action: "Remove",
				force: true,
				expectedWorktreeId: saved.id,
				expectedWorktreeHead: "ref: refs/heads/feature/dock",
			}),
		},
		expect.anything(),
	);
	expect(removed).toHaveBeenCalledOnce();
	expect(reconcileRepositoryRemoval).toHaveBeenCalledWith(saved.id);
	expect(getCommitDraft(saved.id).normal.title).toBe("");
});
it("reserves the tab and rejects duplicate requests even in one event", async () => {
	const pending = deferred<typeof saved>();
	send.mockReturnValueOnce(pending.promise);
	const { result } = setup();
	let finish!: Promise<void>;
	act(() => {
		finish = result.current.mutate("Remove", target);
		void result.current.mutate("Remove", target);
	});
	expect(send).toHaveBeenCalledTimes(1);
	expect(getCommitDraft(saved.id).closing).toBe(true);
	editCommitDraft(saved.id, { title: "Late input", body: "" });
	expect(getCommitDraft(saved.id).normal.title).toBe("");
	await act(async () => {
		pending.resolve(saved);
		await finish;
	});
	expect(removed).toHaveBeenCalledOnce();
	expect(getCommitDraft(saved.id).closing).toBeFalsy();
});
it("cancels confirmation when the source tab changes", async () => {
	const { result, rerender } = setup();
	rerender("other");
	expect(result.current.removeTarget).toBeNull();
	await act(() => result.current.mutate("Remove", target, { force: true }));
	expect(send).not.toHaveBeenCalled();
	expect(removed).not.toHaveBeenCalled();
});
it("rejects a different saved identity at the same path", async () => {
	const { result, rerender } = setup();
	repositories[0] = { ...saved, id: "new-tab" };
	rerender("main");
	await act(() => result.current.mutate("Remove", target, { force: true }));
	expect(result.current.removalError).toMatch(/tab changed/i);
	expect(send).not.toHaveBeenCalled();
	expect(removed).not.toHaveBeenCalled();
	expect(reconcileRepositoryRemoval).not.toHaveBeenCalled();
});
it("passes the exact detached HEAD and no saved ID when there is no tab", async () => {
	repositories.length = 0;
	const detached = {
		...target,
		branchName: null,
		detachedHead: "b".repeat(64),
	};
	send.mockResolvedValueOnce(null);
	const { result } = setup();
	act(() => result.current.manage("Remove", detached));
	await act(() => result.current.mutate("Remove", detached));
	expect(send).toHaveBeenCalledWith(
		expect.objectContaining({
			arguments: expect.objectContaining({
				expectedWorktreeHead: detached.detachedHead,
				expectedWorktreeId: null,
				force: false,
			}),
		}),
		expect.anything(),
	);
	expect(removed).toHaveBeenCalledWith(detached.path);
	expect(reconcileRepositoryRemoval).not.toHaveBeenCalled();
});
it("never clears a different draft on an inconsistent response", async () => {
	const other = { ...saved, id: "unrelated", path: "C:/Lab/Sea" };
	editCommitDraft(other.id, { title: "Unrelated message", body: "" });
	try {
		send.mockResolvedValueOnce(other);
		const { result } = setup();
		await act(() => result.current.mutate("Remove", target));
		expect(result.current.removalError).toMatch(/response/i);
		expect(getCommitDraft(other.id).normal.title).toBe("Unrelated message");
		expect(reconcileRepositoryRemoval).not.toHaveBeenCalled();
		expect(removed).not.toHaveBeenCalled();
	} finally {
		forgetCommitDraft(other.id);
	}
});
it("warns that Git can still be running after a timeout and keeps the tab", async () => {
	send.mockRejectedValueOnce(
		new Error("Timed out waiting for 'ManageWorktree' response."),
	);
	const { result } = setup();
	await act(() => result.current.mutate("Remove", target));
	expect(result.current.removalError).toMatch(/check.*before retrying/i);
	expect(result.current.removeTarget).toEqual(target);
	expect(removed).not.toHaveBeenCalled();
	expect(reconcileRepositoryRemoval).not.toHaveBeenCalled();
	expect(result.current.busyPath).toBeNull();
});
