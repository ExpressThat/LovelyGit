import { Cloud, GitBranch, Tag } from "@/components/icons/lovelyIcons";
import type { RepositoryRefItem } from "@/generated/types";
import { cn } from "@/lib/utils";

export function CommitDetailsRefPill({
	className,
	refItem,
	wide = false,
}: {
	className?: string;
	refItem: RepositoryRefItem;
	wide?: boolean;
}) {
	const Icon =
		refItem.kind === "Tag"
			? Tag
			: refItem.kind === "Remote"
				? Cloud
				: GitBranch;
	const kindLabel =
		refItem.kind === "Tag"
			? "Tag"
			: refItem.kind === "Remote"
				? "Remote branch"
				: "Local branch";
	return (
		<span
			aria-label={`${kindLabel}: ${refItem.name}`}
			className={cn(
				"inline-flex min-w-0 max-w-full items-center gap-1 rounded border bg-card px-1.5 py-0.5 text-xs text-muted-foreground",
				wide && "w-full",
				className,
			)}
			role="img"
			title={refItem.name}
		>
			<Icon aria-hidden="true" className="size-3 shrink-0" />
			<span className="truncate">{refItem.name}</span>
		</span>
	);
}
