import { describe, expect, it } from "vitest";
import {
	hasCommitSearchFilter,
	isCommitSearchDateRangeValid,
	isKnownCommitSearchScope,
	toSearchBoundaries,
} from "./commitSearchFilters";

describe("commit search filters", () => {
	it.each([
		"1969-12-31",
		"2026-02-29",
		"0001-01-01",
		"invalid",
	])("does not silently normalize an unsupported date (%s)", (date) => {
		const filters = { afterDate: "", author: "", beforeDate: "", scope: "" };
		expect(isCommitSearchDateRangeValid({ ...filters, afterDate: date })).toBe(
			false,
		);
		expect(isCommitSearchDateRangeValid({ ...filters, beforeDate: date })).toBe(
			false,
		);
	});

	it.each([
		"1970-01-01",
		"2024-02-29",
	])("accepts the full UTC day %s", (date) => {
		const filters = {
			afterDate: date,
			author: "",
			beforeDate: date,
			scope: "",
		};
		expect(isCommitSearchDateRangeValid(filters)).toBe(true);
		const bounds = toSearchBoundaries(filters);
		expect(
			Number(bounds.beforeUnixSeconds) - Number(bounds.afterUnixSeconds),
		).toBe(86400);
	});

	it("uses UTC day boundaries and makes the until day inclusive", () => {
		expect(
			toSearchBoundaries({
				afterDate: "2024-06-01",
				author: "",
				beforeDate: "2024-06-30",
				scope: "",
			}),
		).toEqual({
			afterUnixSeconds: 1717200000,
			beforeUnixSeconds: 1719792000,
		});
	});

	it("recognizes filter-only searches and invalid reversed ranges", () => {
		expect(
			hasCommitSearchFilter({
				author: "Alice",
				afterDate: "",
				beforeDate: "",
				scope: "",
			}),
		).toBe(true);
		expect(
			isCommitSearchDateRangeValid({
				afterDate: "2024-07-02",
				author: "",
				beforeDate: "2024-07-01",
				scope: "",
			}),
		).toBe(false);
	});

	it("accepts display and full ref names but rejects partial suggestions", () => {
		const refs = [
			{
				commitHash: "a".repeat(40),
				kind: "Local" as const,
				name: "main",
				remoteUrl: null,
			},
			{
				commitHash: "b".repeat(40),
				kind: "Tag" as const,
				name: "v1.0",
				remoteUrl: null,
			},
		];
		expect(isKnownCommitSearchScope("main", refs)).toBe(true);
		expect(isKnownCommitSearchScope("refs/heads/main", refs)).toBe(true);
		expect(isKnownCommitSearchScope("refs/tags/v1.0", refs)).toBe(true);
		expect(isKnownCommitSearchScope("ma", refs)).toBe(false);
	});
});
