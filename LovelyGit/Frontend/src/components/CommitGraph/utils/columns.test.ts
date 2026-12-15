import { describe, expect, it } from "vitest";
import { COL_MIN, COL_ORDER } from "../constants";
import {
	columnBounds,
	graphTableMinimum,
	resizePair,
	resolveWidths,
} from "./columns";

describe("commit graph column layout", () => {
	it("saves space for the subject when the repository only needs one lane", () => {
		const narrow = resolveWidths(514, null, 1);
		const standard = resolveWidths(723, null, 1);
		expect(standard.graph).toBeLessThanOrEqual(80);
		expect(standard.message).toBeGreaterThanOrEqual(260);
		expect(narrow.hash).toBeGreaterThanOrEqual(84);
		expect(narrow.message).toBeGreaterThanOrEqual(140);
		expect(resolveWidths(723, null, 20).graph).toBeGreaterThan(standard.graph);
		expect(resolveWidths(723, null, 20).message).toBeGreaterThanOrEqual(200);
	});

	it("preserves a complete, scrollable table below the readable minimum", () => {
		expect(graphTableMinimum).toBeLessThanOrEqual(510);
		for (const width of [0, 100, 320, 480, 514.7, 723, 878, 1280, 2700]) {
			for (const lanes of [0, 1, 14, 1000]) {
				const widths = resolveWidths(width, null, lanes);
				expect(Object.values(widths).reduce((a, b) => a + b, 0)).toBe(
					Math.max(Math.floor(width), graphTableMinimum),
				);
				for (const key of COL_ORDER) {
					expect(widths[key]).toBeGreaterThanOrEqual(COL_MIN[key]);
					expect(Number.isInteger(widths[key])).toBe(true);
				}
			}
		}
	});

	it("resizes just the adjacent pair at the rendered size and clamps both sides", () => {
		const displayed = resolveWidths(760, null, 7);
		const resized = resizePair(displayed, "graph", 22);
		expect(resized).toEqual({
			...displayed,
			graph: displayed.graph + 22,
			message: displayed.message - 22,
		});
		expect(resolveWidths(760, resized, 1)).toEqual(resized);
		expect(resolveWidths(850, resized, 1).message).toBe(resized.message + 90);
		expect(resolveWidths(270, resized, 1)).toEqual(COL_MIN);
		expect(resizePair(displayed, "graph", -5000).graph).toBe(COL_MIN.graph);
		expect(resizePair(displayed, "graph", 5000).message).toBe(COL_MIN.message);
		expect(resizePair(displayed, "author", 50)).toEqual(displayed);
		expect(columnBounds(displayed, "graph")).toEqual({
			min: COL_MIN.graph,
			max: displayed.graph + displayed.message - COL_MIN.message,
		});
	});
});
