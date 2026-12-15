// @vitest-environment jsdom
import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, expect, it, vi } from "vitest";
import {
	activateCommitGraphSession,
	currentSessionRepositoryId,
	session,
} from "@/components/CommitGraph/hooks/commitGraphSession";
import { useRepositoryAvailability } from "./useRepositoryAvailability";

type Event = { repositoryId: string };
const mocks = vi.hoisted(() => ({
	check: vi.fn(),
	subscribe: vi.fn(),
	unsubscribe: vi.fn(),
}));
vi.mock("@/lib/commands", () => ({
	sendRequestWithResponse: mocks.check,
	subscribeToServerEvent: mocks.subscribe,
}));
let notify: (event: Event) => void;
beforeEach(() => {
	vi.resetAllMocks();
	notify = () => {};
	mocks.subscribe.mockImplementation(
		(name: string, listener: typeof notify) => {
			if (name === "RepositoryLocationChanged") notify = listener;
			return mocks.unsubscribe;
		},
	);
});

it("tracks disappearance and restoration in place without focus or an unrelated request", async () => {
	mocks.check
		.mockResolvedValueOnce({})
		.mockRejectedValueOnce(new Error("Folder moved"))
		.mockResolvedValueOnce({});
	const { result, unmount } = renderHook(() =>
		useRepositoryAvailability("active"),
	);
	await waitFor(() => expect(result.current.readyId).toBe("active"));
	act(() => notify({ repositoryId: "inactive" }));
	expect(mocks.check).toHaveBeenCalledTimes(1);
	await act(async () => notify({ repositoryId: "active" }));
	expect(result.current.readyId).toBeNull();
	expect(result.current.error).toBe("Folder moved");
	await act(async () => notify({ repositoryId: "active" }));
	expect(result.current.readyId).toBe("active");
	expect(result.current.error).toBeNull();
	unmount();
	expect(mocks.unsubscribe).toHaveBeenCalledOnce();
	act(() => notify({ repositoryId: "active" }));
	expect(mocks.check).toHaveBeenCalledTimes(3);
});

it("rechecks once after an in-flight availability request if the folder changes again", async () => {
	let finish!: (value: unknown) => void;
	mocks.check
		.mockReturnValueOnce(
			new Promise((resolve) => {
				finish = resolve;
			}),
		)
		.mockRejectedValueOnce(new Error("Drive disconnected"));
	const { result } = renderHook(() => useRepositoryAvailability("active"));
	act(() => {
		notify({ repositoryId: "active" });
		notify({ repositoryId: "active" });
	});
	expect(mocks.check).toHaveBeenCalledOnce();
	await act(async () => finish({}));
	expect(mocks.check).toHaveBeenCalledTimes(2);
	expect(result.current.readyId).toBeNull();
	expect(result.current.error).toBe("Drive disconnected");
});

it("does not let a queued notification restore a tab after switching", async () => {
	let finish!: (value: unknown) => void;
	mocks.check
		.mockReturnValueOnce(
			new Promise((resolve) => {
				finish = resolve;
			}),
		)
		.mockResolvedValueOnce({});
	const { result, rerender } = renderHook(
		(id: string) => useRepositoryAvailability(id),
		{ initialProps: "old" },
	);
	const oldListener = notify;
	act(() => notify({ repositoryId: "old" }));
	rerender("new");
	await waitFor(() => expect(result.current.readyId).toBe("new"));
	await act(async () => {
		finish({});
		oldListener({ repositoryId: "old" });
	});
	expect(mocks.check).toHaveBeenCalledTimes(2);
	expect(result.current.readyId).toBe("new");
});

it("drops the previous graph even if the folder is replaced before the next check", async () => {
	let finish!: (value: unknown) => void;
	mocks.check.mockResolvedValueOnce({}).mockReturnValueOnce(
		new Promise((resolve) => {
			finish = resolve;
		}),
	);
	const { result } = renderHook(() => useRepositoryAvailability("active"));
	await waitFor(() => expect(result.current.readyId).toBe("active"));
	activateCommitGraphSession("active");
	session.currentBranchName = "old";
	act(() => notify({ repositoryId: "active" }));
	expect(result.current.checking).toBe(true);
	expect(result.current.readyId).toBeNull();
	expect(currentSessionRepositoryId()).toBeNull();
	await act(async () => finish({}));
	expect(result.current.readyId).toBe("active");
	expect(session.currentBranchName).toBeNull();
});
