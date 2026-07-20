import { describe, expect, it } from "vitest";
import {
	isNativeMessageTypeWithRequest,
	isNativeMessageTypeWithResponse,
} from "./types";

describe("native message contract classification", () => {
	it("classifies bidirectional, request-only, and response-only contracts", () => {
		expect(isNativeMessageTypeWithRequest("GetAllSettings")).toBe(true);
		expect(isNativeMessageTypeWithResponse("GetAllSettings")).toBe(true);
		expect(isNativeMessageTypeWithRequest("SetSetting")).toBe(true);
		expect(isNativeMessageTypeWithResponse("SetSetting")).toBe(false);
		expect(isNativeMessageTypeWithRequest("WorkingTreeChanged")).toBe(false);
		expect(isNativeMessageTypeWithResponse("WorkingTreeChanged")).toBe(true);
	});

	it("rejects unknown message names", () => {
		expect(isNativeMessageTypeWithRequest("UnknownCommand")).toBe(false);
		expect(isNativeMessageTypeWithResponse("UnknownCommand")).toBe(false);
	});
});
