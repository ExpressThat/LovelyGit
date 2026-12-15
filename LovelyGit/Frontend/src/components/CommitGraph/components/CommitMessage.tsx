import { CommitSignatureBadge } from "@/components/CommitSignatureBadge";
import { GitMerge } from "@/components/icons/lovelyIcons";
import type { CommitGraphRow } from "@/generated/types";
import { messagePrefix } from "../utils/format";

export function CommitMessage({ row }: { row: CommitGraphRow }) {
	const subject = messagePrefix(row);
	return (
		<div
			className="flex min-w-0 items-center overflow-hidden whitespace-nowrap"
			title={subject}
		>
			<CommitSignatureBadge compact kind={row.commit.signatureKind} />
			{row.isMergeCommit ? (
				<span
					role="img"
					aria-label="Merge commit"
					title="Merge commit"
					className="mr-1 shrink-0 text-muted-foreground"
				>
					<GitMerge aria-hidden="true" className="size-3" />
				</span>
			) : null}
			<span className="min-w-0 truncate font-semibold text-foreground">
				{subject}
			</span>
		</div>
	);
}
