import type { CommitChangedFile } from "@/generated/types";
import {
	repositoryPathForAccessibleName,
	repositoryPathForDisplay,
} from "@/lib/repositoryPathDisplay";

export function changedFileDisplayPath(file: CommitChangedFile) {
	const path = repositoryPathForDisplay(file.path);
	return file.oldPath
		? `${repositoryPathForDisplay(file.oldPath)} → ${path}`
		: path;
}

export function changedFileAccessiblePath(file: CommitChangedFile) {
	const path = repositoryPathForAccessibleName(file.path);
	return file.oldPath
		? `${repositoryPathForAccessibleName(file.oldPath)} → ${path}`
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
