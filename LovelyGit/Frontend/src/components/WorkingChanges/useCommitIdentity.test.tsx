// @vitest-environment jsdom

import { act, renderHook, waitFor } from "@testing-library/react";

import { afterEach, beforeEach, expect, it, vi } from "vitest";
import type { GitCommitIdentity } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { getToastSnapshot, resetToastsForTests } from "@/lib/toast";
import { deferred } from "@/test/remoteSync";

import { useCommitIdentity } from "./useCommitIdentity";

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
beforeEach(() => {
	send.mockReset();
});
afterEach(resetToastsForTests);
it("locks duplicate writes immediately and rejects stale callbacks after returning to the same ID", async () => {
	const pending = deferred<GitCommitIdentity>();
	send
		.mockResolvedValueOnce(first)
		.mockReturnValueOnce(pending.promise)
		.mockResolvedValueOnce(other)
		.mockResolvedValueOnce(first);
	const { result, rerender } = renderHook(
		(id: string) => useCommitIdentity(id),
		{ initialProps: "A" },
	);
	await waitFor(() => expect(result.current.identity).toEqual(first));
	const prior = result.current;
	act(() => {
		void prior.save("Sam", "sam@example.test");
		void prior.clear();
		void prior.load();
	});
	expect(send).toHaveBeenCalledTimes(2);
	rerender("B");
	await waitFor(() => expect(result.current.identity).toEqual(other));
	rerender("A");
	await waitFor(() => expect(result.current.identity).toEqual(first));
	await act(async () => {
		pending.resolve(other);
		await prior.clear();
		await prior.load();
	});
	expect(send).toHaveBeenCalledTimes(4);
	expect(result.current.identity).toEqual(first);
	expect(getToastSnapshot()).toEqual([]);
});

it("blocks writes during hydration and ignores a late error from a previous read", async () => {
	const pending = deferred<GitCommitIdentity>();
	send.mockReturnValueOnce(pending.promise).mockResolvedValueOnce(other);
	const { result, rerender } = renderHook(
		(id: string) => useCommitIdentity(id),
		{ initialProps: "A" },
	);
	await act(async () => {
		await result.current.clear();
		await result.current.save("Pat", "pat@example.test");
	});
	expect(send).toHaveBeenCalledOnce();
	rerender("B");
	await waitFor(() => expect(result.current.identity).toEqual(other));
	await act(async () => pending.reject(new Error("old drive missing")));
	expect(result.current.identity).toEqual(other);
	expect(result.current.error).toBeNull();
	expect(getToastSnapshot()).toEqual([]);
});
