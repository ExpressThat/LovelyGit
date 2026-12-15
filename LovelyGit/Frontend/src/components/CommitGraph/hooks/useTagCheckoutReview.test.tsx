// @vitest-environment jsdom

import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, expect, it, vi } from "vitest";
import { sendRequestWithResponse } from "@/lib/commands";
import { deferred } from "@/test/remoteSync";
import { useTagCheckoutReview } from "./useTagCheckoutReview";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
const send = vi.mocked(sendRequestWithResponse);
const selected = "c".repeat(40);
const reviewed = { commitHash: "a".repeat(40), subject: "First crossing" };

beforeEach(() => send.mockReset());

it("discards an older reply and immediately drops the review on tab change", async () => {
	const pending = deferred<typeof reviewed>();
	send.mockReturnValueOnce(pending.promise).mockResolvedValueOnce(reviewed);
	const { result, rerender } = renderHook(
		(id: string | null) => useTagCheckoutReview(id, "harbor", selected),
		{ initialProps: "one" as string | null },
	);
	expect(result.current.review).toBeUndefined();
	rerender("two");
	await waitFor(() => expect(result.current.review).toEqual(reviewed));
	await act(async () =>
		pending.resolve({ ...reviewed, subject: "Previous tab" }),
	);
	expect(result.current.review).toEqual(reviewed);
	rerender(null);
	expect(result.current.review).toBeUndefined();
	expect(result.current.retryReview).toBeNull();
	expect(send).toHaveBeenCalledTimes(2);
});

it("allows only a read retry for unavailable or malformed responses", async () => {
	send
		.mockRejectedValueOnce(new Error("Drive offline"))
		.mockResolvedValueOnce({ ...reviewed, commitHash: "partial" })
		.mockResolvedValueOnce(reviewed);
	const { result } = renderHook(() =>
		useTagCheckoutReview("repo", "harbor", selected),
	);
	await waitFor(() => expect(result.current.reviewError).toMatch(/offline/));
	expect(result.current.review).toBeNull();
	act(() => result.current.retryReview?.());
	await waitFor(() => expect(result.current.reviewError).toMatch(/verify/));
	expect(result.current.review).toBeNull();
	act(() => result.current.retryReview?.());
	await waitFor(() => expect(result.current.review).toEqual(reviewed));
	expect(result.current.retryReview).toBeNull();
	expect(send.mock.calls.map(([request]) => request.commandType)).toEqual(
		Array(3).fill("ReviewTagCheckout"),
	);
});
