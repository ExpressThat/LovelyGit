import { expect, it } from "vitest";
import { file, response } from "@/test/optimisticIgnoreFixture";
import { applyOptimisticIgnore } from "./OptimisticWorkingTreeIgnore";

it("remains within the interaction budget for 20,000 files", () => {
	const changes = response(
		Array.from({ length: 20_000 }, (_, index) =>
			file(`path-${index.toString().padStart(5, "0")}.txt`),
		),
	);
	const startedAt = performance.now();

	const result = applyOptimisticIgnore(changes, "path-10000.txt");
	const elapsed = performance.now() - startedAt;

	expect(result.totalCount).toBe(19_999);
	expect(elapsed).toBeLessThan(10);
});
