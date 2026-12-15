// @vitest-environment jsdom
import { act, renderHook } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { sendRequestWithResponse } from "@/lib/commands";
import { toast } from "@/lib/toast";
import { deferred } from "@/test/remoteSync";
import { usePatchApply } from "./usePatchApply";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/toast", () => ({ toast: { error: vi.fn(), success: vi.fn() } }));
const paint = vi.hoisted(() => vi.fn<() => Promise<void>>());
vi.mock("@/lib/waitForBrowserPaint", () => ({ waitForBrowserPaint: paint }));

const patch = {
	fileName: "review.patch",
	path: "C:/patches/review.patch",
	files: [{ path: "intro.md", additions: 2, deletions: 1 }],
	totalAdditions: 2,
	totalDeletions: 1,
	selected: true,
	isTruncated: false,
	reviewId: "f".repeat(64),
};
const send = vi.mocked(sendRequestWithResponse);

describe("checkout-bound patch review", () => {
	beforeEach(() => {
		vi.clearAllMocks();
		send.mockReset();
		paint.mockResolvedValue(undefined);
	});

	it("ignores a late picker and clears a previous tab's review even after switching back", async () => {
		const picker = deferred<typeof patch>();
		send.mockReturnValueOnce(picker.promise).mockResolvedValueOnce(patch);
		const { result, rerender } = renderHook(
			(id: string) => usePatchApply(id, vi.fn()),
			{ initialProps: "one" },
		);
		let choose!: Promise<void>;
		act(() => {
			choose = result.current.choosePatch();
			void result.current.choosePatch();
		});
		rerender("two");
		expect(result.current.isSelecting).toBe(false);
		rerender("one");
		await act(async () => {
			picker.resolve(patch);
			await choose;
		});
		expect(send).toHaveBeenCalledOnce();
		expect(result.current.preview).toBeNull();
		await act(() => result.current.choosePatch());
		expect(result.current.preview).toEqual(patch);
		rerender("two");
		await act(() => result.current.applyPatch());
		expect(result.current.preview).toBeNull();
		expect(send).toHaveBeenCalledTimes(2);
	});

	it("never dispatches after changing checkout during the paint boundary", async () => {
		const gate = deferred<void>();
		paint.mockReturnValueOnce(gate.promise);
		send.mockResolvedValueOnce(patch);
		const changed = vi.fn();
		const { result, rerender } = renderHook(
			(id: string) => usePatchApply(id, changed),
			{ initialProps: "old" },
		);
		await act(() => result.current.choosePatch());
		let apply!: Promise<void>;
		act(() => {
			apply = result.current.applyPatch();
		});
		rerender("new");
		await act(async () => {
			gate.resolve();
			await apply;
		});
		expect(send).toHaveBeenCalledOnce();
		expect(changed).not.toHaveBeenCalled();
		expect(result.current.preview).toBeNull();
		expect(result.current.isApplying).toBe(false);
	});

	it("blocks duplicate dispatch and ignores completion in a different checkout", async () => {
		const git = deferred<void>();
		send.mockResolvedValueOnce(patch).mockReturnValueOnce(git.promise);
		const changed = vi.fn();
		const { result, rerender } = renderHook(
			(id: string) => usePatchApply(id, changed),
			{ initialProps: "old" },
		);
		await act(() => result.current.choosePatch());
		let apply!: Promise<void>;
		await act(async () => {
			apply = result.current.applyPatch();
			void result.current.applyPatch();
		});
		expect(send).toHaveBeenCalledTimes(2);
		rerender("new");
		await act(async () => {
			git.resolve();
			await apply;
		});
		expect(result.current.isApplying).toBe(false);
		expect(changed).not.toHaveBeenCalled();
		expect(toast.success).not.toHaveBeenCalled();
	});

	it("rejects missing reviews and recovers after the next choice", async () => {
		send
			.mockResolvedValueOnce({ ...patch, reviewId: null })
			.mockResolvedValueOnce(patch);
		const { result } = renderHook(() => usePatchApply("one", vi.fn()));
		await act(() => result.current.choosePatch());
		expect(result.current.preview).toBeNull();
		expect(toast.error).toHaveBeenCalledWith(expect.stringContaining("review"));
		await act(() => result.current.choosePatch());
		expect(result.current.preview).toEqual(patch);
	});

	it("requires a fresh choice after a timeout rather than replaying an uncertain write", async () => {
		send
			.mockResolvedValueOnce(patch)
			.mockRejectedValueOnce(
				new Error("Timed out waiting for 'ApplyPatch' response."),
			);
		const changed = vi.fn();
		const { result } = renderHook(() => usePatchApply("one", changed));
		await act(() => result.current.choosePatch());
		await act(() => result.current.applyPatch());
		expect(result.current.preview).toBeNull();
		expect(toast.error).toHaveBeenCalledWith(
			expect.stringContaining("working tree"),
			expect.any(Object),
		);
		await act(() => result.current.applyPatch());
		expect(send).toHaveBeenCalledTimes(2);
		expect(changed).not.toHaveBeenCalled();
	});
	it("keeps a failed patch available for retry and distinguishes a later refresh error", async () => {
		const changed = vi.fn().mockRejectedValue(new Error("refresh failed"));
		send
			.mockRejectedValueOnce(new Error("Drive offline"))
			.mockResolvedValueOnce(patch)
			.mockRejectedValueOnce(new Error("File does not match"))
			.mockResolvedValueOnce(undefined);
		const { result } = renderHook(() => usePatchApply("one", changed));
		await act(() => result.current.choosePatch());
		expect(toast.error).toHaveBeenCalledWith("Drive offline");
		expect(result.current.isSelecting).toBe(false);
		await act(() => result.current.choosePatch());
		await act(() => result.current.applyPatch());
		expect(result.current.problem).toBe("File does not match");
		expect(result.current.preview).toEqual(patch);
		expect(changed).not.toHaveBeenCalled();
		await act(() => result.current.applyPatch());
		expect(result.current.problem).toBeNull();
		expect(result.current.preview).toBeNull();
		expect(changed).toHaveBeenCalledOnce();
		expect(toast.success).toHaveBeenCalledOnce();
		expect(toast.error).toHaveBeenLastCalledWith(
			expect.stringContaining("Patch applied. Refresh"),
		);
	});
});
