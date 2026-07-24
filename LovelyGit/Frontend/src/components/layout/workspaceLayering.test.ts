import { describe, expect, it } from "vitest";
import {
	commitDetailsDrillInMotion,
	horizontalPanelHandleClassName,
	workspaceDrillInLayerClassName,
} from "./workspaceLayering";

describe("workspace layering", () => {
	it("keeps drill-in surfaces above background panel resize handles", () => {
		expect(zIndex(workspaceDrillInLayerClassName)).toBeGreaterThan(
			zIndex(horizontalPanelHandleClassName),
		);
		expect(horizontalPanelHandleClassName).toContain("w-[32px]");
		expect(horizontalPanelHandleClassName).not.toContain(
			"focus-visible:ring-inset",
		);
	});

	it("keeps the commit diff opaque throughout its compact drill-in motion", () => {
		expect(workspaceDrillInLayerClassName).toContain("bg-background");
		expect(commitDetailsDrillInMotion.initial).not.toHaveProperty("opacity");
		expect(commitDetailsDrillInMotion.animate).not.toHaveProperty("opacity");
		expect(commitDetailsDrillInMotion.exit).not.toHaveProperty("opacity");
	});
});

function zIndex(className: string) {
	const token = className.split(" ").find((value) => /^z-\d+$/.test(value));
	if (!token) throw new Error(`Missing numeric z-index in ${className}`);
	return Number(token.slice(2));
}
