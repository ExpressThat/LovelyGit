import type { GitLfsAction, LfsRepositoryState } from "@/generated/types";
import type { NativeRequestBodies } from "@/lib/nativeMessaging/types";
import { resetToastsForTests } from "@/lib/toast";

type Scenario = {
	patterns: string[];
	unavailable?: boolean;
	needsInstall?: boolean;
	blockRead?: boolean;
	readFailure?: string;
	reject?: GitLfsAction;
};
const scenarios = new Map<string, Scenario>();

export function showLfs(id: string, options: Scenario) {
	scenarios.set(id, { ...options, patterns: [...options.patterns] });
	return () => {
		scenarios.delete(id);
		resetToastsForTests();
	};
}

export async function lfsRequest(
	command: "GetGitLfsState" | "ManageGitLfs",
	body: unknown,
): Promise<LfsRepositoryState> {
	const { repositoryId, action, pattern } =
		body as NativeRequestBodies["ManageGitLfs"];
	const scenario = scenarios.get(repositoryId);
	if (!scenario) throw new Error("Missing LFS example.");
	if (command === "GetGitLfsState") {
		if (scenario.blockRead) return new Promise(() => {});
		if (scenario.readFailure) {
			const detail = scenario.readFailure;
			scenario.readFailure = undefined;
			throw new Error(detail);
		}
	} else {
		if (scenario.unavailable) throw new Error("Git LFS is unavailable.");
		if (scenario.reject === action) {
			scenario.reject = undefined;
			throw new Error(
				"The cache is locked. Close the other process and try again.",
			);
		}
		if (action === "Install") scenario.needsInstall = false;
		if (action === "Track" && pattern && !scenario.patterns.includes(pattern))
			scenario.patterns.push(pattern);
		if (action === "Untrack")
			scenario.patterns = scenario.patterns.filter((row) => row !== pattern);
	}
	return {
		isAvailable: !scenario.unavailable,
		isInitialized: !scenario.needsInstall && !scenario.unavailable,
		hasTrackedPatterns: scenario.patterns.length > 0,
		trackedPatterns: [...scenario.patterns],
	};
}
