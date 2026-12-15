import type {
	NativeMessageTypesWithRequest,
	NativeRequestBodies,
} from "@/lib/nativeMessaging/types";
import { deferred } from "@/test/remoteSync";
import { addition, diff } from "@/test/workingDiff";

export const compact = diff({
	compactLineCount: 2,
	compactLineSchema: "tuple-v2:gzip-base64:utf-8",
	// Two inserted rows, West pier and East pier.
	compactLinesGzipBase64:
		"H4sIAAAAAAAACouOzivNydEx1FFS0lEKTy0uUSjITC1CY3vmFacWlaSmKMXqQJQbgZW7JiKUILMRymMBQqsunl8AAAA=",
	status: "Added",
});

const commands = new Set<string>([
	"GetWorkingTreeFileDiff",
	"StageWorkingTreeLine",
	"StageWorkingTreeHunk",
	"UnstageWorkingTreeLine",
	"UnstageWorkingTreeHunk",
]);
const sessions = new Map<string, ReturnType<typeof createSession>>();

function createSession() {
	return { moves: 0, failed: false, gate: deferred<void>() };
}

export function resetDiff(id: string) {
	const current = createSession();
	sessions.set(id, current);
	return () => {
		current.gate.resolve();
		sessions.delete(id);
	};
}
export function releaseDiff(id: string) {
	sessions.get(id)?.gate.resolve();
}

export function diffRequest(
	command: NativeMessageTypesWithRequest,
	body: unknown,
) {
	if (!commands.has(command)) return;
	return run(command, body);
}

async function run(command: string, body: unknown) {
	const args = body as NativeRequestBodies["GetWorkingTreeFileDiff"];
	const id = args.repositoryId;
	const session = sessions.get(id);
	if (!session)
		throw new Error("No isolated diff fixture for this repository.");
	if (command !== "GetWorkingTreeFileDiff") {
		if (id === "diff-write") await session.gate.promise;
		if (id === "diff-stale" && !session.failed) {
			session.failed = true;
			throw new Error(
				"The file changed. Refresh the diff and select the lines again.",
			);
		}
		session.moves += command.endsWith("Hunk") ? 2 : 1;
		return {};
	}
	if (id === "diff-loading") await session.gate.promise;
	if (id === "diff-retry" && session.moves && !session.failed) {
		session.failed = true;
		throw new Error("The drive is offline.");
	}
	if (id === "diff-binary") return diff({ isBinary: true });
	if (id === "diff-empty" || session.moves >= 2)
		return diff({ hasDifferences: false });
	if (id === "diff-write" && !session.moves) return compact;
	if (session.moves === 1 && args.group !== "Unstaged")
		throw new Error("The file is now tracked.");
	return diff({
		viewMode: args.viewMode,
		status: session.moves ? "Modified" : "Added",
		lines: session.moves
			? [addition(2, "East pier")]
			: [addition(1, "West pier"), addition(2, "East pier")],
	});
}
