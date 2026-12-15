// @vitest-environment jsdom

import { act, renderHook } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { CloneRepositoryProgressNotification } from "@/generated/types";
import { useCloneRepository } from "./useCloneRepository";

const mocks = vi.hoisted(() => ({
	send: vi.fn(),
	subscribe: vi.fn(),
	reconcileRepository: vi.fn(),
	setCurrentRepositoryId: vi.fn(),
	error: vi.fn(),
	info: vi.fn(),
	success: vi.fn(),
}));
vi.mock("@/lib/commands", () => ({
	sendRequestWithResponse: mocks.send,
	subscribeToServerEvent: mocks.subscribe,
}));
vi.mock("@/lib/repositoryContext", () => ({
	useRepositoryContext: () => mocks,
}));
vi.mock("@/lib/toast", () => ({ toast: mocks }));

function pending() {
	let reject!: (failure: Error) => void;
	const promise = new Promise<never>((_, decline) => {
		reject = decline;
	});
	return { promise, reject };
}

function startClone() {
	const clone = pending();
	mocks.send.mockReturnValueOnce(clone.promise);
	const { result } = renderHook(() => useCloneRepository());
	act(() => {
		result.current.setOpen(true);
		result.current.updateRemoteUrl("https://example.test/harbor.git");
		result.current.setParentPath("Z:/Work");
	});
	let request!: Promise<void>;
	act(() => {
		request = result.current.cloneRepository();
	});
	const operationId = mocks.send.mock.calls[0][0].arguments.operationId;
	const publish = mocks.subscribe.mock.calls[0][1] as (
		event: CloneRepositoryProgressNotification,
	) => void;
	const progress = {
		operationId,
		stage: "Receiving",
		message: "Receiving objects",
		percent: 20,
		phasePercent: 30,
	};
	act(() => publish(progress));
	return { result, request, clone, progress, publish };
}

describe("Clone request lifecycle", () => {
	beforeEach(() => {
		vi.resetAllMocks();
	});

	it("ignores a late cancellation failure after the original operation ends and allows retry", async () => {
		const cancel = pending();
		const { result, request, clone } = startClone();
		mocks.send.mockReturnValueOnce(cancel.promise);
		let cancellation!: Promise<void>;
		act(() => {
			cancellation = result.current.cancelClone();
		});
		await act(async () => {
			clone.reject(new Error("Clone canceled."));
			await request;
			cancel.reject(new Error("Already finished"));
			await cancellation;
		});
		expect(result.current.status).toBe("idle");
		expect(result.current.canClone).toBe(true);
		expect(mocks.info).toHaveBeenCalledWith("Clone canceled");
		expect(mocks.error).not.toHaveBeenCalled();
		expect(mocks.reconcileRepository).not.toHaveBeenCalled();
		mocks.send.mockResolvedValueOnce({
			id: "new",
			name: "harbor",
			path: "Z:/Work/harbor",
		});
		await act(() => result.current.cloneRepository());
		expect(mocks.setCurrentRepositoryId).toHaveBeenCalledWith("new");
		expect(result.current.open).toBe(false);
	});

	it("holds the canceling state through stray updates and restores progress if cancellation fails", async () => {
		const { result, request, clone, publish, progress } = startClone();
		const cancel = pending();
		mocks.send.mockReturnValueOnce(cancel.promise);
		let cancellation!: Promise<void>;
		act(() => {
			cancellation = result.current.cancelClone();
		});
		act(() => publish({ ...progress, percent: 50 }));
		expect(result.current.progress?.stage).toBe("Canceling");
		await act(async () => {
			cancel.reject(new Error("Could not stop"));
			await cancellation;
		});
		expect(mocks.error).toHaveBeenCalledWith("Could not stop");
		expect(result.current.status).toBe("cloning");
		expect(result.current.progress).toEqual(progress);
		await act(async () => {
			clone.reject(new Error("Network failed"));
			await request;
		});
		expect(result.current.status).toBe("idle");
		expect(mocks.reconcileRepository).not.toHaveBeenCalled();
	});

	it("does not turn independent failures into cancellation notices", async () => {
		const { result, request, clone } = startClone();
		mocks.send.mockResolvedValueOnce(undefined);
		await act(() => result.current.cancelClone());
		await act(async () => {
			clone.reject(new Error("Destination already exists"));
			await request;
		});
		expect(mocks.error).toHaveBeenCalledWith("Destination already exists");
		expect(mocks.info).not.toHaveBeenCalled();
		expect(result.current.canClone).toBe(true);
		expect(mocks.setCurrentRepositoryId).not.toHaveBeenCalled();
	});

	it("allows only one clone and one cancellation per operation before React updates", async () => {
		const { result, request, clone } = startClone();
		mocks.send.mockResolvedValue(undefined);
		await act(async () => {
			await Promise.all([
				result.current.cancelClone(),
				result.current.cancelClone(),
			]);
			clone.reject(new Error("Clone canceled."));
			await request;
		});
		expect(mocks.send).toHaveBeenCalledTimes(2);
		expect(mocks.reconcileRepository).not.toHaveBeenCalled();
		expect(result.current.status).toBe("idle");
		const next = pending();
		mocks.send.mockReturnValueOnce(next.promise);
		await act(async () => {
			const first = result.current.cloneRepository();
			const second = result.current.cloneRepository();
			next.reject(new Error("Canceled by remote"));
			await Promise.all([first, second]);
		});
		expect(mocks.send).toHaveBeenCalledTimes(3);
		expect(mocks.error).toHaveBeenCalledWith("Canceled by remote");
		expect(mocks.reconcileRepository).not.toHaveBeenCalled();
	});
});
