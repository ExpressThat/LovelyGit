import type { CommitChangedFile } from "@/generated/types";

export function changedFileDisplayPath(file: CommitChangedFile) {
	return file.oldPath ? `${file.oldPath} → ${file.path}` : file.path;
}

export function changedFileAccessibleLabel(
	file: CommitChangedFile,
	hasLineStats: boolean,
) {
	const parts = [changedFileDisplayPath(file), changedFileStatusLabel(file)];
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
