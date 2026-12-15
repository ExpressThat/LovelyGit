// @vitest-environment jsdom
import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import type { RepositoryWorktreeItem } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { getToastSnapshot, resetToastsForTests } from "@/lib/toast";
import { deferred } from "@/test/remoteSync";
import { useWorktreeMutations } from "./useWorktreeMutations";

const saved = { id: "linked", name: "Review", path: "C:/review" };
const linked: RepositoryWorktreeItem = {
	branchName: "review",
	detachedHead: null,
	isCurrent: false,
	isMain: false,
	isLocked: false,
	lockReason: "",
	path: saved.path,
};
const refresh = vi.fn();
const lock = vi.fn();
const remove = vi.fn();
const reconcile = vi.fn();
const forget = vi.fn();
const select = vi.fn();
vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/repositoryContext", () => ({
	useRepositoryContext: () => ({
		repositories: [saved],
		reconcileRepository: reconcile,
		reconcileRepositoryRemoval: forget,
		setCurrentRepositoryId: select,
	}),
}));
const send = vi.mocked(sendRequestWithResponse);
beforeEach(() => {
	vi.clearAllMocks();
	send.mockReset().mockResolvedValue(null);
});
afterEach(resetToastsForTests);

function setup() {
	return renderHook(
		(repositoryId: string) =>
			useWorktreeMutations({
				repositoryId,
				onRepositoryChanged: refresh,
				onWorktreeLockChanged: lock,
				onWorktreeRemoved: remove,
			}),
		{ initialProps: "main" },
	);
}

it("reserves creation immediately and keeps the branch for retry", async () => {
	const { result } = setup();
	act(() => result.current.setCreateBranchName("review"));
	send.mockRejectedValueOnce(new Error("Folder is not empty"));
	await act(async () => {
		await Promise.all([
			result.current.create(saved.path),
			result.current.create(saved.path),
			result.current.mutate("Unlock", linked),
		]);
	});
	expect(send).toHaveBeenCalledTimes(1);
	expect(result.current.busyPath).toBeNull();
	expect(result.current.createBranchName).toBe("review");
	expect(result.current.dialogError).toBe("Folder is not empty");
	expect(getToastSnapshot()).toEqual([]);
	expect(refresh).not.toHaveBeenCalled();
	await act(() => result.current.create("C:/empty"));
	expect(result.current.createBranchName).toBeNull();
	expect(result.current.dialogError).toBeNull();
	expect(refresh).toHaveBeenCalledOnce();
});

it("drops stale dialogs and callbacks even after returning to the source tab", async () => {
	const { result, rerender } = setup();
	act(() => result.current.setCreateBranchName("review"));
	const previous = result.current;
	rerender("other");
	expect(result.current.createBranchName).toBeNull();
	act(() => result.current.manage("Lock", linked));
	rerender("main");
	expect(result.current.lockTarget).toBeNull();
	await act(async () => {
		previous.manage("Lock", linked);
		previous.setCreateBranchName("old");
		await previous.create(saved.path);
		await previous.mutate("Open", linked);
	});
	expect(result.current.lockTarget).toBeNull();
	expect(result.current.createBranchName).toBeNull();
	expect(send).not.toHaveBeenCalled();
});

it("does not release or refresh a newer tab when a create finishes", async () => {
	const first = deferred<null>();
	const second = deferred<null>();
	send.mockReturnValueOnce(first.promise).mockReturnValueOnce(second.promise);
	const { result, rerender } = setup();
	act(() => result.current.setCreateBranchName("review"));
	let creating!: Promise<void>;
	act(() => {
		creating = result.current.create(saved.path);
	});
	rerender("other");
	expect(result.current.busyPath).toBeNull();
	act(() => result.current.setCreateBranchName("other"));
	let next!: Promise<void>;
	act(() => {
		next = result.current.create("C:/other");
	});
	await act(async () => {
		first.resolve(null);
		await creating;
	});
	expect(refresh).not.toHaveBeenCalled();
	expect(result.current.busyPath).toBe("C:/other");
	expect(result.current.createBranchName).toBe("other");
	await act(async () => {
		second.resolve(null);
		await next;
	});
	expect(refresh).toHaveBeenCalledOnce();
	expect(result.current.busyPath).toBeNull();
});

it.each([
	"switch",
	"unmount",
])("reconciles Open without stealing focus after %s", async (change) => {
	const opening = deferred<typeof saved>();
	send.mockReturnValueOnce(opening.promise);
	const { result, rerender, unmount } = setup();
	let pending!: Promise<void>;
	act(() => {
		pending = result.current.mutate("Open", linked);
	});
	if (change === "switch") rerender("other");
	else unmount();
	await act(async () => {
		opening.resolve(saved);
		await pending;
	});
	expect(reconcile).toHaveBeenCalledWith(saved);
	expect(select).not.toHaveBeenCalled();
	expect(getToastSnapshot()).toEqual([]);
});

it.each([
	"Lock",
	"Remove",
] as const)("finishes %s without editing another tab's rows", async (action) => {
	const operation = deferred<typeof saved>();
	send.mockReturnValueOnce(operation.promise);
	const { result, rerender } = setup();
	act(() => result.current.manage(action, linked));
	let pending!: Promise<void>;
	act(() => {
		pending = result.current.mutate(action, linked);
	});
	rerender("other");
	act(() => result.current.manage("Lock", linked));
	await act(async () => {
		operation.resolve(saved);
		await pending;
	});
	expect(result.current.lockTarget).toEqual(linked);
	expect(lock).not.toHaveBeenCalled();
	expect(remove).not.toHaveBeenCalled();
	if (action === "Remove") expect(forget).toHaveBeenCalledWith(saved.id);
	else expect(forget).not.toHaveBeenCalled();
});

it("reports a lock timeout in place and clears it on dismissal", async () => {
	const { result } = setup();
	act(() => result.current.manage("Lock", linked));
	send.mockRejectedValueOnce(new Error("Timed out"));
	await act(() => result.current.mutate("Lock", linked));
	expect(result.current.dialogError).toMatch(/check.*before retrying/i);
	expect(result.current.lockTarget).toEqual(linked);
	expect(getToastSnapshot()).toEqual([]);
	expect(lock).not.toHaveBeenCalled();
	act(() => result.current.setLockTarget(null));
	expect(result.current.dialogError).toBeNull();
});

it("keeps Open failures in the create dialog and closes it after a successful retry", async () => {
	const { result } = setup();
	act(() => result.current.setCreateBranchName("review"));
	send
		.mockRejectedValueOnce(new Error("Drive offline"))
		.mockResolvedValueOnce(saved);
	await act(() => result.current.mutate("Open", linked));
	expect(result.current.dialogError).toBe("Drive offline");
	expect(select).not.toHaveBeenCalled();
	expect(result.current.createBranchName).toBe("review");
	await act(() => result.current.mutate("Open", linked));
	expect(result.current.dialogError).toBeNull();
	expect(result.current.createBranchName).toBeNull();
	expect(select).toHaveBeenCalledWith(saved.id);
});

it("identifies a failed background operation without editing a different tab", async () => {
	const operation = deferred<null>();
	send.mockReturnValueOnce(operation.promise);
	const { result, rerender } = setup();
	act(() => result.current.setCreateBranchName("review"));
	let pending!: Promise<void>;
	act(() => {
		pending = result.current.create(saved.path);
	});
	rerender("other");
	act(() => result.current.manage("Lock", linked));
	await act(async () => {
		operation.reject(new Error("Drive offline"));
		await pending;
	});
	expect(result.current.dialogError).toBeNull();
	expect(result.current.lockTarget).toEqual(linked);
	expect(getToastSnapshot()).toMatchObject([
		{ kind: "error", message: "Drive offline", description: saved.path },
	]);
});
