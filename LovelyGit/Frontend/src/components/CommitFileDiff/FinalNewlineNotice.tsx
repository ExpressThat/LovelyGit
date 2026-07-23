import type { CommitFileDiffResponse } from "@/generated/types";

export function FinalNewlineNotice({ diff }: { diff: CommitFileDiffResponse }) {
	if (
		diff.isBinary ||
		(!diff.oldMissingFinalNewline && !diff.newMissingFinalNewline)
	) {
		return null;
	}

	return (
		<aside
			aria-label="Final newline status"
			className="flex shrink-0 flex-wrap gap-x-4 gap-y-1 border-b bg-muted/60 px-3 py-1.5 font-mono text-muted-foreground text-xs"
		>
			{diff.oldMissingFinalNewline ? (
				<span>Before: no newline at end of file</span>
			) : null}
			{diff.newMissingFinalNewline ? (
				<span>After: no newline at end of file</span>
			) : null}
		</aside>
	);
}
