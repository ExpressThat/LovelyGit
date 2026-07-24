import { describe, expect, it } from "vitest";
import {
	repositoryPathForAccessibleName,
	repositoryPathForDisplay,
} from "./repositoryPathDisplay";

describe("repositoryPathDisplay", () => {
	it("leaves ordinary Unicode and emoji paths unchanged", () => {
		const path = "src/日本語/combining-e\u0301/rocket-🚀.txt";

		expect(repositoryPathForDisplay(path)).toBe(path);
		expect(repositoryPathForAccessibleName(path)).toBe(path);
	});

	it.each([
		["\u202e", "right-to-left override", "202E"],
		["\u200b", "zero width space", "200B"],
		["\u2066", "left-to-right isolate", "2066"],
		["\u2069", "pop directional isolate", "2069"],
	])("exposes an invisible %s character", (character, name, codePoint) => {
		const path = `src/before${character}after.txt`;

		expect(repositoryPathForDisplay(path)).toBe(
			`src/before[U+${codePoint}]after.txt`,
		);
		expect(repositoryPathForAccessibleName(path)).toBe(
			`src/before[${name}, U+${codePoint}]after.txt`,
		);
	});

	it("names control characters without changing the underlying string", () => {
		expect(repositoryPathForDisplay("a\tb\nc")).toBe("a[U+0009]b[U+000A]c");
		expect(repositoryPathForAccessibleName("a\tb\nc")).toBe(
			"a[tab, U+0009]b[line feed, U+000A]c",
		);
	});
});
