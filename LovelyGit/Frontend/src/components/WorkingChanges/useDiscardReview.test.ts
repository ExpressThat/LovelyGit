// @vitest-environment jsdom
import { act, renderHook } from "@testing-library/react";
import { beforeEach, expect, it, vi } from "vitest";
import type { WorkingTreeChangedFile } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { deferred } from "@/test/remoteSync";
import { useDiscardReview } from "./useDiscardReview";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
const send = vi.mocked(sendRequestWithResponse);
const files: WorkingTreeChangedFile[] = [
	{
		path: "note.txt",
		group: "Untracked",
		status: "Added",
		oldPath: null,
		isBinary: false,
		additions: 1,
		deletions: 0,
	},
];

beforeEach(() => {
	send.mockReset();
});

it("cannot confirm before review, ignores cancellation, then accepts only the next selection", async () => {
	const first = deferred<{ review: string }>();
	send
		.mockReturnValueOnce(first.promise)
		.mockResolvedValueOnce({ review: "next" });
	const { result } = renderHook(() => useDiscardReview("one"));
	act(() => {
		void result.current.setDiscardFiles(files);
	});
	expect(result.current.discardReview?.review).toBeNull();
	expect(send).toHaveBeenCalledWith(
		{
			commandType: "ReviewWorkingTreeDiscard",
			arguments: { repositoryId: "one", files, expectedReview: null },
		},
		expect.anything(),
	);
	await act(() => result.current.setDiscardFiles([]));
	expect(result.current.discardReview).toBeNull();
	const next = [{ ...files[0], path: "other.txt" }];
	await act(() => result.current.setDiscardFiles(next));
	await act(async () => {
		first.resolve({ review: "old" });
		await first.promise;
	});
	expect(result.current.discardReview).toMatchObject({
		files: next,
		review: "next",
	});
});

it("disowns an in-flight review when the repository changes", async () => {
	const request = deferred<{ review: string }>();
	send.mockReturnValueOnce(request.promise);
	const { result, rerender } = renderHook(
		(id: string) => useDiscardReview(id),
		{ initialProps: "one" },
	);
	const first = result.current;
	act(() => {
		void first.setDiscardFiles(files);
	});
	rerender("two");
	expect(first.isCurrentRepository()).toBe(false);
	await act(async () => {
		request.resolve({ review: "old" });
		await request.promise;
	});
	expect(result.current.discardReview).toBeNull();
	await act(() => first.setDiscardFiles(files));
	expect(send).toHaveBeenCalledOnce();
});

it("keeps errors and missing replies unconfirmed and permits a fresh review", async () => {
	send
		.mockRejectedValueOnce(new Error("Access denied"))
		.mockResolvedValueOnce(undefined)
		.mockResolvedValueOnce({ review: "valid" });
	const { result } = renderHook(() => useDiscardReview("one"));
	await act(() => result.current.setDiscardFiles(files));
	expect(result.current.discardReview).toMatchObject({
		error: "Access denied",
		review: null,
	});
	await act(() => result.current.setDiscardFiles(files));
	expect(result.current.discardReview).toMatchObject({
		error: "Could not verify the selected files.",
		review: null,
	});
	await act(() => result.current.setDiscardFiles(files));
	expect(result.current.discardReview).toMatchObject({
		error: null,
		review: "valid",
	});
});
