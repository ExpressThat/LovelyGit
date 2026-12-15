import type { CommitChangedFile } from "@/generated/types";

export function CommitChangedFileStats({
	file,
	visible,
}: {
	file: CommitChangedFile;
	visible: boolean;
}) {
	return visible ? (
		<div className="shrink-0 font-mono text-xs">
			<span className="sr-only">
				{file.additions.toLocaleString()} additions,{" "}
			</span>
			<span
				aria-hidden="true"
				className="text-emerald-800 dark:text-emerald-400"
			>
				+{file.additions.toLocaleString()}
			</span>{" "}
			<span className="sr-only">
				{file.deletions.toLocaleString()} deletions
			</span>
			<span aria-hidden="true" className="text-red-800 dark:text-red-400">
				-{file.deletions.toLocaleString()}
			</span>
		</div>
	) : null;
}
