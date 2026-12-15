import type { NativeRequestBodies } from "@/lib/nativeMessaging/types";
import { deferred } from "@/test/remoteSync";

export const harborCommit = "a761e73004197ea4a3724aa1937b78a768ac6e2c";
export const harborAnnotation = "e".repeat(40);

export function reviewTag(body: unknown) {
	const request = body as NativeRequestBodies["ReviewTagCheckout"];
	if (request.repositoryId === "loading") return new Promise<never>(() => {});
	if (request.repositoryId === "offline")
		throw new Error("The checkout is offline.");
	const target = request.selectedObjectHash;
	return {
		commitHash: target === harborAnnotation ? harborCommit : target,
		subject: "Publish the evening crossing schedule",
	};
}

const trials = new Map<
	string,
	{
		commit: string;
		pending?: ReturnType<typeof deferred<void>>;
	}
>();

export function tagTrial(id: string, mode: "ready" | "moved" | "pending") {
	const pending = mode === "pending" ? deferred<void>() : undefined;
	trials.set(id, {
		commit: mode === "moved" ? "b".repeat(40) : harborCommit,
		pending,
	});
	return () => {
		pending?.resolve();
		trials.delete(id);
	};
}

export function restoreTag(id: string) {
	const trial = trials.get(id);
	if (!trial) throw new Error("Missing tag fixture");
	trial.commit = harborCommit;
}

export async function checkoutTag(body: unknown) {
	const args = body as NativeRequestBodies["CheckoutTag"];
	const trial = trials.get(args.repositoryId);
	if (!trial || args.tagName !== "harbor")
		throw new Error("Unknown tag fixture");
	if (args.expectedCommitHash !== trial.commit) {
		throw new Error(
			"Tag 'harbor' moved. Close this dialog and review the new commit.",
		);
	}
	await trial.pending?.promise;
	return {};
}
