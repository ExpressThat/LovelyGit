import type { CommitGraphRow } from "@/generated/types";
import { formatDate } from "../utils/format";

export function AuthorCell({ row }: { row: CommitGraphRow }) {
	const date = formatDate(row.commit.date);
	return (
		<div
			className="truncate text-foreground"
			title={`${row.commit.author} <${row.commit.email || "unknown"}> · ${date}`}
		>
			{row.commit.author} <span className="text-muted-foreground">{date}</span>
		</div>
	);
}
