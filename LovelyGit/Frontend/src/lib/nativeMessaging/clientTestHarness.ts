import { vi } from "vitest";
import type { NativeMessageType as NativeMessageTypeValue } from "./types";

export async function createNativeMessagingHarness(nativeAvailable = true) {
	const transport = await import("./transport");
	const performance = await import("./performance");
	const receivers = new Map<
		NativeMessageTypeValue,
		(payload?: string) => void
	>();
	vi.mocked(transport.hasNativeMessaging).mockReturnValue(nativeAvailable);
	vi.mocked(transport.registerNativeMessageHandler).mockImplementation(
		(messageType, callback) => {
			receivers.set(messageType, (payload) => callback(messageType, payload));
			return true;
		},
	);
	const client = await import("./client");
	return {
		client,
		performance,
		receive: (messageType: NativeMessageTypeValue, payload?: string) =>
			receivers.get(messageType)?.(payload),
		sentRequest: () =>
			vi.mocked(transport.sendNativeMessage).mock.calls.at(-1)?.[1] as {
				messageId: string;
			},
		transport,
	};
}
