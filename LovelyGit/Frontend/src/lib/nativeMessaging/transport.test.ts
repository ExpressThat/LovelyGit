// @vitest-environment jsdom

import { beforeEach, describe, expect, it, vi } from "vitest";
import {
	hasNativeMessaging,
	registerNativeMessageHandler,
	sendNativeMessage,
} from "./transport";

describe("native messaging transport", () => {
	beforeEach(() => {
		delete window.infiniframe;
	});

	it("reports availability only when the host sender exists", () => {
		expect(hasNativeMessaging()).toBe(false);
		window.infiniframe = {
			messaging: {
				assignMessageReceivedHandler: vi.fn(),
				sendMessageToHost: vi.fn(),
			},
		};
		expect(hasNativeMessaging()).toBe(true);
	});

	it("passes messages to the host without reshaping them", () => {
		const sendMessageToHost = vi.fn();
		window.infiniframe = {
			messaging: {
				assignMessageReceivedHandler: vi.fn(),
				sendMessageToHost,
			},
		};
		const request = { body: { repositoryId: "repo" }, messageId: "id" };

		sendNativeMessage("FetchRepository", request);

		expect(sendMessageToHost).toHaveBeenCalledWith("FetchRepository", request);
	});

	it("registers only the requested native message and retains its type", () => {
		const handlers = new Map<string, (payload?: string) => void>();
		window.infiniframe = {
			messaging: {
				assignMessageReceivedHandler: (type, handler) =>
					handlers.set(type, handler),
				sendMessageToHost: vi.fn(),
			},
		};
		const callback = vi.fn();

		expect(registerNativeMessageHandler("WorkingTreeChanged", callback)).toBe(
			true,
		);
		expect(handlers.size).toBe(1);
		handlers.get("WorkingTreeChanged")?.("payload");
		expect(callback).toHaveBeenCalledWith("WorkingTreeChanged", "payload");
	});

	it("returns false when the host cannot register handlers", () => {
		expect(registerNativeMessageHandler("WorkingTreeChanged", vi.fn())).toBe(
			false,
		);
	});
});
