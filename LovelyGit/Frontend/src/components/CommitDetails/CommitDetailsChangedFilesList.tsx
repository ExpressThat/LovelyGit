import type { CommitChangedFile } from "@/generated/types";
import { CommitChangedFileRow, changedFileKey } from "./CommitChangedFileRow";
import {
	getChangedFileListHeight,
	MAX_VISIBLE_CHANGED_FILES,
} from "./commitChangedFilesLayout";
import { VirtualCommitChangedFilesList } from "./VirtualCommitChangedFilesList";

export { getChangedFileListHeight } from "./commitChangedFilesLayout";

type ChangedFilesListProps = {
	files: CommitChangedFile[];
	hasLineStats: boolean;
	onOpenBlame: (file: CommitChangedFile) => void;
	onOpenHistory: (file: CommitChangedFile) => void;
	onSelectFile: (file: CommitChangedFile) => void;
};

export function CommitDetailsChangedFilesList({
	files,
	hasLineStats,
	onOpenBlame,
	onOpenHistory,
	onSelectFile,
}: ChangedFilesListProps) {
	if (files.length === 0) {
		return (
			<section
				aria-label="Changed files"
				className="rounded-md border border-dashed p-3 text-center text-muted-foreground text-xs"
				// biome-ignore lint/a11y/noRedundantRoles: WebView2 leaves this named empty-state section generic.
				role="region"
			>
				No files changed against this parent.
			</section>
		);
	}
	if (files.length <= MAX_VISIBLE_CHANGED_FILES) {
		return (
			<ul
				aria-label="Changed files"
				className="custom-scrollbar list-none overflow-x-hidden overflow-y-auto p-0"
				data-changed-files-list="ordinary"
				// biome-ignore lint/a11y/noRedundantRoles: WebView2 drops implicit list semantics when list markers are removed.
				role="list"
				style={{ height: `${getChangedFileListHeight(files.length)}px` }}
			>
				{files.map((file, index) => (
					<li
						aria-posinset={index + 1}
						aria-setsize={files.length}
						key={changedFileKey(file)}
						// biome-ignore lint/a11y/noRedundantRoles: WebView2 also drops implicit list-item semantics after markers are removed.
						role="listitem"
					>
						<CommitChangedFileRow
							file={file}
							hasLineStats={hasLineStats}
							index={index}
							onOpenBlame={onOpenBlame}
							onOpenHistory={onOpenHistory}
							onSelectFile={onSelectFile}
						/>
					</li>
				))}
			</ul>
		);
	}

	return (
		<VirtualCommitChangedFilesList
			files={files}
			hasLineStats={hasLineStats}
			onOpenBlame={onOpenBlame}
			onOpenHistory={onOpenHistory}
			onSelectFile={onSelectFile}
		/>
	);
}
