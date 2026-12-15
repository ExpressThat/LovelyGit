import {
	invalidateBisectState,
	setCachedBisectState,
} from "@/components/TopNavBar/components/bisectStateCache";
import type { GitBisectState } from "@/generated/types";
import type { NativeRequestBodies } from "@/lib/nativeMessaging/types";
import { mergeRow } from "../stories/fixtures/graph";

export function bisectState(
	overrides: Partial<GitBisectState> = {},
): GitBisectState {
	return {
		badCommit: "b".repeat(40),
		currentCommit: "c".repeat(40),
		currentSubject: "Restore keyboard navigation in the graph",
		firstBadCommit: null,
		goodCommits: [mergeRow.commit.hash],
		isActive: true,
		isNoCheckout: false,
		revisionError: null,
		startingReference: "main",
		stateId: "review-1",
		...overrides,
	};
}
type Trial = { state: GitBisectState; offline?: boolean; blocked?: boolean };
const trials = new Map<string, Trial>();

export function startBisectTrial(id: string, options: Partial<Trial> = {}) {
	const state = options.state ?? bisectState({ isNoCheckout: true });
	trials.set(id, { state, ...options });
	setCachedBisectState(id, state);
	return () => {
		trials.delete(id);
		invalidateBisectState(id);
	};
}

export function bisectRequest(
	command: "GetBisectState" | "ManageBisect",
	body: unknown,
) {
	const args = body as NativeRequestBodies["ManageBisect"];
	const trial = trials.get(args.repositoryId);
	if (!trial) throw new Error("Unknown bisect fixture.");
	if (trial.offline) {
		trial.offline = false;
		throw new Error("The checkout is offline.");
	}
	if (command === "GetBisectState") return trial.state;
	if (args.action === "Start") {
		if (
			args.goodCommit !== mergeRow.commit.hash ||
			args.expectedStateId !== null
		)
			throw new Error("Check the known-good commit.");
		if (trial.blocked) {
			trial.blocked = false;
			throw new Error("Local changes would be overwritten.");
		}
		trial.state = bisectState();
	} else {
		if (args.expectedStateId !== trial.state.stateId)
			throw new Error("The bisect session changed.");
		trial.state =
			args.action === "Reset"
				? bisectState({ isActive: false, stateId: null })
				: {
						...trial.state,
						firstBadCommit: trial.state.badCommit,
						stateId: "review-2",
					};
	}
	return trial.state;
}
