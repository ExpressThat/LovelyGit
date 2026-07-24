import type { CommitChangedFile } from "@/generated/types";

export function changedFileDisplayPath(file: CommitChangedFile) {
	return file.oldPath ? `${file.oldPath} → ${file.path}` : file.path;
}

export function changedFileAccessibleLabel(
	file: CommitChangedFile,
	hasLineStats: boolean,
) {
	const status = file.status === "TypeChanged" ? "Type changed" : file.status;
	const parts = [changedFileDisplayPath(file), status];
	if (file.isBinary) parts.push("binary");
	if (hasLineStats) {
		parts.push(
			`${file.additions.toLocaleString()} additions`,
			`${file.deletions.toLocaleString()} deletions`,
		);
	}
	return parts.join(", ");
}
