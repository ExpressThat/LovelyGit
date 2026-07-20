import { recordNativeMessagePerformance } from "./performance";
import {
	hasNativeMessaging,
	registerNativeMessageHandler,
	sendNativeMessage,
} from "./transport";
import {
	isNativeMessageTypeWithRequest,
	isNativeMessageTypeWithResponse,
	type NativeMessageRequest,
	type NativeMessageResponse,
	type NativeMessageTypesWithRequestAndResponse,
	type NativeMessageTypesWithRequest as NativeMessageTypesWithRequestValue,
	type NativeMessageTypesWithRequestWithoutResponse,
	type NativeMessageTypesWithResponse as NativeMessageTypesWithResponseValue,
	type NativeMessageType as NativeMessageTypeValue,
	type NativeRequestBodies,
	type NativeResponseBodies,
	type NativeSubscriber,
} from "./types";

type PendingRequest = {
	resolve: (body: unknown) => void;
	reject: (error: Error) => void;
	startedAt: number;
	timeoutId: number;
};

const defaultTimeoutMs = 10_000;
const pendingRequests = new Map<string, PendingRequest>();
const subscribers = new Map<
	NativeMessageTypesWithResponseValue,
	Set<NativeSubscriber<NativeMessageTypesWithResponseValue>>
>();
const registeredMessageTypes = new Set<NativeMessageTypesWithResponseValue>();

export function requestNativeMessage<
	TMessageType extends NativeMessageTypesWithRequestAndResponse,
>(
	messageType: TMessageType,
	body: NativeRequestBodies[TMessageType],
	timeoutMs?: number,
): Promise<NativeResponseBodies[TMessageType]>;
export function requestNativeMessage<
	TMessageType extends NativeMessageTypesWithRequestWithoutResponse,
>(
	messageType: TMessageType,
	body: NativeRequestBodies[TMessageType],
	timeoutMs?: number,
): void;
export function requestNativeMessage<
	TMessageType extends NativeMessageTypesWithRequestValue,
>(
	messageType: TMessageType,
	body: NativeRequestBodies[TMessageType],
	timeoutMs = defaultTimeoutMs,
) {
	if (!isNativeMessageTypeWithRequest(messageType)) {
		throw new Error(`'${messageType}' cannot be sent from the frontend.`);
	}

	const expectsResponse = isNativeMessageTypeWithResponse(messageType);
	if (expectsResponse) ensureMessageHandlerRegistered(messageType);

	if (!hasNativeMessaging()) {
		const error = new Error("Native messaging is unavailable.");
		if (expectsResponse) {
			return Promise.reject(error);
		}

		throw error;
	}

	const messageId = crypto.randomUUID();
	const request: NativeMessageRequest<TMessageType> = {
		messageId,
		body,
	};

	if (!expectsResponse) {
		sendNativeMessage(messageType, request);
		return;
	}

	return new Promise<unknown>((resolve, reject) => {
		const pendingKey = getPendingKey(messageType, messageId);
		const timeoutId = window.setTimeout(() => {
			pendingRequests.delete(pendingKey);
			reject(new Error(`Timed out waiting for '${messageType}' response.`));
		}, timeoutMs);

		pendingRequests.set(pendingKey, {
			resolve: resolve as (body: unknown) => void,
			reject,
			startedAt: performance.now(),
			timeoutId,
		});

		try {
			sendNativeMessage(messageType, request);
		} catch (error) {
			window.clearTimeout(timeoutId);
			pendingRequests.delete(pendingKey);
			reject(error);
		}
	});
}

export function subscribeNativeMessage<
	TMessageType extends NativeMessageTypesWithResponseValue,
>(messageType: TMessageType, callback: NativeSubscriber<TMessageType>) {
	ensureMessageHandlerRegistered(messageType);

	const typedSubscribers = getSubscribers(messageType);
	typedSubscribers.add(
		callback as NativeSubscriber<NativeMessageTypesWithResponseValue>,
	);

	return () => {
		typedSubscribers.delete(
			callback as NativeSubscriber<NativeMessageTypesWithResponseValue>,
		);
		if (
			typedSubscribers.size === 0 &&
			subscribers.get(messageType) === typedSubscribers
		) {
			subscribers.delete(messageType);
		}
	};
}

function ensureMessageHandlerRegistered(
	messageType: NativeMessageTypesWithResponseValue,
) {
	if (registeredMessageTypes.has(messageType)) return;
	if (registerNativeMessageHandler(messageType, handleNativeResponse)) {
		registeredMessageTypes.add(messageType);
	}
}

function handleNativeResponse<TMessageType extends NativeMessageTypeValue>(
	messageType: TMessageType,
	payload?: string,
) {
	if (!isNativeMessageTypeWithResponse(messageType)) {
		return;
	}

	const responseMessageType =
		messageType as NativeMessageTypesWithResponseValue;
	const response = parseResponse(responseMessageType, payload);
	if (!response) {
		return;
	}

	const pendingKey = getPendingKey(messageType, response.messageId);
	const pendingRequest = pendingRequests.get(pendingKey);
	if (pendingRequest) {
		window.clearTimeout(pendingRequest.timeoutId);
		pendingRequests.delete(pendingKey);
		recordNativeMessagePerformance(
			responseMessageType,
			response as NativeMessageResponse<NativeMessageTypesWithResponseValue>,
			performance.now() - pendingRequest.startedAt,
		);

		if (response.success) {
			pendingRequest.resolve(response.body);
		} else {
			pendingRequest.reject(
				new Error(response.error ?? "Native message failed."),
			);
		}
	}

	const responseSubscribers = subscribers.get(responseMessageType);
	if (!responseSubscribers) return;
	for (const subscriber of responseSubscribers) {
		subscriber(
			response as NativeMessageResponse<NativeMessageTypesWithResponseValue>,
		);
	}
}

function parseResponse<
	TMessageType extends NativeMessageTypesWithResponseValue,
>(_messageType: TMessageType, payload?: string) {
	if (payload === undefined) {
		return null;
	}

	try {
		const response = JSON.parse(payload) as Partial<
			NativeMessageResponse<TMessageType>
		>;
		if (
			typeof response.messageId !== "string" ||
			typeof response.success !== "boolean"
		) {
			return null;
		}

		return response as NativeMessageResponse<TMessageType>;
	} catch {
		return null;
	}
}

function getSubscribers(messageType: NativeMessageTypesWithResponseValue) {
	let typedSubscribers = subscribers.get(messageType);
	if (!typedSubscribers) {
		typedSubscribers = new Set();
		subscribers.set(messageType, typedSubscribers);
	}

	return typedSubscribers;
}

function getPendingKey(messageType: NativeMessageTypeValue, messageId: string) {
	return `${messageType}:${messageId}`;
}

export { hasNativeMessaging };
