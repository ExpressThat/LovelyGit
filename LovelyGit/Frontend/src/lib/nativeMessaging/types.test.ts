import { describe, expect, it } from "vitest";
import {
	isNativeMessageTypeWithRequest,
	isNativeMessageTypeWithResponse,
	NativeMessageType,
} from "./types";

describe("native message contract classification", () => {
	it("classifies bidirectional, request-only, and response-only contracts", () => {
		expect(
			isNativeMessageTypeWithRequest(NativeMessageType.GetAllSettings),
		).toBe(true);
		expect(
			isNativeMessageTypeWithResponse(NativeMessageType.GetAllSettings),
		).toBe(true);
		expect(isNativeMessageTypeWithRequest(NativeMessageType.SetSetting)).toBe(
			true,
		);
		expect(isNativeMessageTypeWithResponse(NativeMessageType.SetSetting)).toBe(
			false,
		);
		expect(
			isNativeMessageTypeWithRequest(NativeMessageType.WorkingTreeChanged),
		).toBe(false);
		expect(
			isNativeMessageTypeWithResponse(NativeMessageType.WorkingTreeChanged),
		).toBe(true);
	});

	it("rejects unknown message names", () => {
		expect(isNativeMessageTypeWithRequest("UnknownCommand")).toBe(false);
		expect(isNativeMessageTypeWithResponse("UnknownCommand")).toBe(false);
	});
});
