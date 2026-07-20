// @vitest-environment jsdom

import { beforeEach, describe, expect, it, vi } from "vitest";
import { createNativeMessagingHarness as createHarness } from "./clientTestHarness";

vi.mock("./performance", () => ({
	recordNativeMessagePerformance: vi.fn(),
}));
vi.mock("./transport", () => ({
	hasNativeMessaging: vi.fn(),
	registerNativeMessageHandler: vi.fn(),
	sendNativeMessage: vi.fn(),
}));

describe("native messaging client", () => {
	beforeEach(() => {
		vi.resetModules();
		vi.clearAllMocks();
	});

	it("correlates a successful response and records its duration", async () => {
		const harness = await createHarness();
		const response = harness.client.requestNativeMessage("GetAllSettings", {});
		const request = harness.sentRequest();

		harness.receive(
			"GetAllSettings",
			JSON.stringify({
				body: { Theme: "Dark" },
				messageId: request.messageId,
				success: true,
			}),
		);

		await expect(response).resolves.toEqual({ Theme: "Dark" });
		expect(
			harness.performance.recordNativeMessagePerformance,
		).toHaveBeenCalledWith(
			"GetAllSettings",
			expect.objectContaining({ messageId: request.messageId, success: true }),
			expect.any(Number),
		);
	});

	it("rejects a correlated native failure", async () => {
		const harness = await createHarness();
		const response = harness.client.requestNativeMessage("GetAllSettings", {});
		const request = harness.sentRequest();

		harness.receive(
			"GetAllSettings",
			JSON.stringify({
				error: "settings unavailable",
				messageId: request.messageId,
				success: false,
			}),
		);

		await expect(response).rejects.toThrow("settings unavailable");
	});

	it("times out requests and ignores their late responses", async () => {
		vi.useFakeTimers();
		try {
			const harness = await createHarness();
			const response = harness.client.requestNativeMessage(
				"GetAllSettings",
				{},
				25,
			);
			const request = harness.sentRequest();
			const rejection = expect(response).rejects.toThrow("Timed out waiting");

			await vi.advanceTimersByTimeAsync(25);
			await rejection;
			harness.receive(
				"GetAllSettings",
				JSON.stringify({
					body: {},
					messageId: request.messageId,
					success: true,
				}),
			);
			expect(
				harness.performance.recordNativeMessagePerformance,
			).not.toHaveBeenCalled();
		} finally {
			vi.useRealTimers();
		}
	});

	it("sends fire-and-forget commands without creating a promise", async () => {
		const harness = await createHarness();
		const result = harness.client.requestNativeMessage("SetSetting", {
			setting: null,
			valueJson: null,
		});

		expect(result).toBeUndefined();
		expect(harness.transport.sendNativeMessage).toHaveBeenCalledOnce();
		expect(
			harness.transport.registerNativeMessageHandler,
		).not.toHaveBeenCalled();
	});

	it("registers response handlers lazily and once per used message type", async () => {
		const harness = await createHarness();

		harness.client.subscribeNativeMessage("WorkingTreeChanged", vi.fn());
		harness.client.subscribeNativeMessage("WorkingTreeChanged", vi.fn());
		harness.client.subscribeNativeMessage("CommitGraphChanged", vi.fn());

		expect(
			harness.transport.registerNativeMessageHandler,
		).toHaveBeenCalledTimes(2);
		expect(
			harness.transport.registerNativeMessageHandler,
		).toHaveBeenNthCalledWith(1, "WorkingTreeChanged", expect.any(Function));
		expect(
			harness.transport.registerNativeMessageHandler,
		).toHaveBeenNthCalledWith(2, "CommitGraphChanged", expect.any(Function));
	});

	it("retries handler registration after the native receiver is unavailable", async () => {
		const harness = await createHarness();
		vi.mocked(harness.transport.registerNativeMessageHandler)
			.mockReturnValueOnce(false)
			.mockReturnValueOnce(true);

		harness.client.subscribeNativeMessage("WorkingTreeChanged", vi.fn());
		harness.client.subscribeNativeMessage("WorkingTreeChanged", vi.fn());

		expect(
			harness.transport.registerNativeMessageHandler,
		).toHaveBeenCalledTimes(2);
	});

	it("rejects or throws when the native host is unavailable", async () => {
		const harness = await createHarness(false);

		await expect(
			harness.client.requestNativeMessage("GetAllSettings", {}),
		).rejects.toThrow("Native messaging is unavailable");
		expect(() =>
			harness.client.requestNativeMessage("SetSetting", {
				setting: null,
				valueJson: null,
			}),
		).toThrow("Native messaging is unavailable");
	});

	it("releases a pending request when the native send throws", async () => {
		vi.useFakeTimers();
		try {
			const harness = await createHarness();
			vi.mocked(harness.transport.sendNativeMessage).mockImplementationOnce(
				() => {
					throw new Error("host disconnected");
				},
			);

			const response = harness.client.requestNativeMessage(
				"GetAllSettings",
				{},
			);
			const request = harness.sentRequest();

			await expect(response).rejects.toThrow("host disconnected");
			expect(vi.getTimerCount()).toBe(0);
			harness.receive(
				"GetAllSettings",
				JSON.stringify({
					body: {},
					messageId: request.messageId,
					success: true,
				}),
			);
			expect(
				harness.performance.recordNativeMessagePerformance,
			).not.toHaveBeenCalled();
		} finally {
			vi.useRealTimers();
		}
	});

	it("delivers valid notifications until unsubscribed", async () => {
		const harness = await createHarness();
		const subscriber = vi.fn();
		const unsubscribe = harness.client.subscribeNativeMessage(
			"WorkingTreeChanged",
			subscriber,
		);
		const response = JSON.stringify({
			body: { repositoryId: "repo" },
			messageId: "event",
			success: true,
		});

		harness.receive("WorkingTreeChanged", "bad");
		harness.receive("WorkingTreeChanged", response);
		unsubscribe();
		harness.receive("WorkingTreeChanged", response);

		expect(subscriber).toHaveBeenCalledOnce();
		expect(subscriber).toHaveBeenCalledWith(
			expect.objectContaining({ messageId: "event", success: true }),
		);
	});

	it("keeps shared notifications active until the final subscriber leaves", async () => {
		const harness = await createHarness();
		const first = vi.fn();
		const second = vi.fn();
		const unsubscribeFirst = harness.client.subscribeNativeMessage(
			"WorkingTreeChanged",
			first,
		);
		const unsubscribeSecond = harness.client.subscribeNativeMessage(
			"WorkingTreeChanged",
			second,
		);
		const response = JSON.stringify({
			body: { repositoryId: "repo" },
			messageId: "event",
			success: true,
		});

		unsubscribeFirst();
		harness.receive("WorkingTreeChanged", response);
		unsubscribeSecond();
		harness.receive("WorkingTreeChanged", response);
		const third = vi.fn();
		harness.client.subscribeNativeMessage("WorkingTreeChanged", third);
		unsubscribeFirst();
		harness.receive("WorkingTreeChanged", response);

		expect(first).not.toHaveBeenCalled();
		expect(second).toHaveBeenCalledOnce();
		expect(third).toHaveBeenCalledOnce();
		expect(
			harness.transport.registerNativeMessageHandler,
		).toHaveBeenCalledOnce();
	});
});
