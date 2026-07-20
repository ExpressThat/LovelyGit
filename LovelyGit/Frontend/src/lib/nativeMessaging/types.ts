import {
	NativeMessageType as GeneratedNativeMessageType,
	type NativeMessageTypesWithRequest as GeneratedNativeMessageTypesWithRequestValue,
	type NativeMessageTypesWithResponse as GeneratedNativeMessageTypesWithResponseValue,
	type NativeMessageType as GeneratedNativeMessageTypeValue,
	isNativeMessageTypeWithRequest as generatedIsNativeMessageTypeWithRequest,
	isNativeMessageTypeWithResponse as generatedIsNativeMessageTypeWithResponse,
	type NativeMessageTypesWithRequestAndResponse,
	type NativeMessageTypesWithRequestWithoutResponse,
	type NativeMessageTypesWithResponseWithoutRequest,
	type NativeRequestBodies,
	type NativeResponseBodies,
} from "@/generated/native-message-contracts";
import type {
	NativeMessageRequest as GeneratedNativeMessageRequest,
	NativeMessageResponse as GeneratedNativeMessageResponse,
} from "@/generated/types";

export const NativeMessageType = GeneratedNativeMessageType;
export const isNativeMessageTypeWithRequest =
	generatedIsNativeMessageTypeWithRequest;
export const isNativeMessageTypeWithResponse =
	generatedIsNativeMessageTypeWithResponse;
export type NativeMessageType = GeneratedNativeMessageTypeValue;
export type NativeMessageTypesWithRequest =
	GeneratedNativeMessageTypesWithRequestValue;
export type NativeMessageTypesWithResponse =
	GeneratedNativeMessageTypesWithResponseValue;
export type {
	NativeMessageTypesWithRequestAndResponse,
	NativeMessageTypesWithRequestWithoutResponse,
	NativeMessageTypesWithResponseWithoutRequest,
	NativeRequestBodies,
	NativeResponseBodies,
};

export type NativeMessageRequest<
	TMessageType extends NativeMessageTypesWithRequest,
> = GeneratedNativeMessageRequest<NativeRequestBodies[TMessageType]>;

export type NativeMessageResponse<
	TMessageType extends NativeMessageTypesWithResponse,
> = GeneratedNativeMessageResponse<NativeResponseBodies[TMessageType]>;

export type NativeSubscriber<
	TMessageType extends NativeMessageTypesWithResponse,
> = (response: NativeMessageResponse<TMessageType>) => void;
