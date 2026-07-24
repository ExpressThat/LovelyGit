import type { CommitChangedFile } from "@/generated/types";
import {
	gitNameForAccessibleName,
	gitNameForDisplay,
} from "@/lib/gitNameDisplay";

export function changedFileDisplayPath(file: CommitChangedFile) {
	const path = gitNameForDisplay(file.path);
	return file.oldPath ? `${gitNameForDisplay(file.oldPath)} → ${path}` : path;
}

export function changedFileAccessiblePath(file: CommitChangedFile) {
	const path = gitNameForAccessibleName(file.path);
	return file.oldPath
		? `${gitNameForAccessibleName(file.oldPath)} → ${path}`
		: path;
}

export function changedFileAccessibleLabel(
	file: CommitChangedFile,
	hasLineStats: boolean,
	accessiblePath = changedFileAccessiblePath(file),
) {
	const parts = [accessiblePath, changedFileStatusLabel(file)];
	if (shouldDescribeAsBinary(file)) parts.push("binary");
	if (hasLineStats) {
		parts.push(
			`${file.additions.toLocaleString()} additions`,
			`${file.deletions.toLocaleString()} deletions`,
		);
	}
	return parts.join(", ");
}

export function changedFileStatusLabel(file: CommitChangedFile) {
	switch (file.status) {
		case "ModeChanged":
			return "File mode changed";
		case "SymlinkChanged":
			return "Symbolic link changed";
		case "SubmoduleChanged":
			return "Submodule changed";
		case "TypeChanged":
			return "Type changed";
		default:
			return file.status;
	}
}

export function shouldDescribeAsBinary(file: CommitChangedFile) {
	return file.isBinary && file.status !== "SubmoduleChanged";
}
