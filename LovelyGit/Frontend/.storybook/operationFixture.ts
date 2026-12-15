import type { NativeRequestBodies } from "@/lib/nativeMessaging/types";

type Trial = "retry" | "offline" | "merge" | "pending";
const trials = new Map<string, { state: Trial | "done" }>();

export function startOperationTrial(id: string, state: Trial) {
	trials.set(id, { state });
	return () => {
		trials.delete(id);
	};
}

export async function operationRequest(
	command:
		| "GetRepositoryOperationState"
		| "AbortRepositoryOperation"
		| "ContinueRepositoryOperation",
	body: unknown,
) {
	const args = body as NativeRequestBodies["AbortRepositoryOperation"];
	const trial = trials.get(args.repositoryId);
	if (command === "GetRepositoryOperationState") {
		if (!trial || trial.state === "done")
			return { operation: null, operationId: null };
		if (trial.state === "offline") {
			trial.state = "merge";
			throw new Error("The checkout is unavailable.");
		}
		return { operation: "Merge", operationId: "harbor-merge" };
	}
	if (
		!trial ||
		trial.state === "done" ||
		args.operation !== "Merge" ||
		args.expectedOperationId !== "harbor-merge"
	)
		throw new Error("The operation changed.");
	if (trial.state === "retry") {
		trial.state = "merge";
		throw new Error(
			"Another Git process is using the index. Wait for it to finish.",
		);
	}
	if (trial.state === "pending") return new Promise<never>(() => {});
	trial.state = "done";
	return command === "AbortRepositoryOperation"
		? {}
		: { isCompleted: true, operation: null, message: null };
}
