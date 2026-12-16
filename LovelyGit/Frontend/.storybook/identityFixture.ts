import type { GitCommitIdentity } from "@/generated/types";
import type { NativeRequestBodies } from "@/lib/nativeMessaging/types";
import { resetToastsForTests } from "@/lib/toast";

export const localIdentity: GitCommitIdentity = {
	name: "Quinn Ellis",
	email: "quinn@example.invalid",
	nameSource: "Repository",
	emailSource: "Repository",
	isComplete: true,
	hasRepositoryOverride: true,
};
const defaults: GitCommitIdentity = {
	name: "Robin Vale",
	email: "robin@example.invalid",
	nameSource: "Global",
	emailSource: "Global",
	isComplete: true,
	hasRepositoryOverride: false,
};
type Scenario = {
	identity: GitCommitIdentity;
	offline?: boolean;
	failure?: string;
	pending?: "read" | "save";
};
const examples = new Map<string, Scenario>();
export function showIdentity(id: string, options: Partial<Scenario> = {}) {
	examples.set(id, { identity: localIdentity, ...options });
	return () => {
		examples.delete(id);
		resetToastsForTests();
	};
}

export async function identityRequest(
	command: "GetCommitIdentity" | "ManageCommitIdentity",
	body: unknown,
): Promise<GitCommitIdentity> {
	const { repositoryId, clearRepositoryOverride, name, email } =
		body as NativeRequestBodies["ManageCommitIdentity"];
	const example = examples.get(repositoryId);
	if (command === "GetCommitIdentity") {
		if (!example) return { ...localIdentity };
		if (example.pending === "read") return new Promise(() => {});
		if (example.offline) {
			example.offline = false;
			throw new Error("The repository drive is offline.");
		}
		return { ...example.identity };
	}
	if (!example) throw new Error("Missing identity example.");
	if (example.pending === "save") return new Promise(() => {});
	if (example.failure) {
		const detail = example.failure;
		example.failure = undefined;
		throw new Error(detail);
	}
	example.identity = clearRepositoryOverride
		? defaults
		: { ...localIdentity, name: name ?? null, email: email ?? null };
	return { ...example.identity };
}
