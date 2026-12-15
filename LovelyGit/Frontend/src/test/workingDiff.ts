import type {
	CommitFileDiffLine,
	CommitFileDiffResponse,
	WorkingTreeChangedFile,
} from "@/generated/types";

export function file(
	overrides: Partial<WorkingTreeChangedFile> = {},
): WorkingTreeChangedFile {
	return {
		additions: 0,
		deletions: 0,
		group: "Staged",
		isBinary: false,
		oldPath: null,
		path: "src/file.txt",
		status: "Modified",
		...overrides,
	};
}

export function diff(
	overrides: Partial<CommitFileDiffResponse> = {},
): CommitFileDiffResponse {
	return {
		commitHash: "WORKTREE",
		compactLineCount: 0,
		compactLineSchema: "",
		compactLinesGzipBase64: "",
		compactSourceBundleGzipBase64: "",
		compactSourceSchema: "",
		hasDifferences: true,
		isBinary: false,
		isTruncated: false,
		lines: [],
		newLineEnding: "\n",
		newLineEndingOverrides: [],
		newMissingFinalNewline: false,
		oldLineEnding: "\n",
		oldLineEndingOverrides: [],
		oldMissingFinalNewline: false,
		path: "src/file.txt",
		status: "Modified",
		truncationMessage: "",
		viewMode: "SideBySide",
		virtualChangeType: "",
		virtualLineCount: 0,
		virtualText: "",
		virtualTextEncoding: "",
		virtualTextGzipBase64: "",
		...overrides,
	};
}

export function addition(
	newLineNumber: number,
	newText: string,
): CommitFileDiffLine {
	return {
		changeType: "Inserted",
		newLineNumber,
		newText,
		oldLineNumber: null,
		oldText: "",
		text: newText,
		changeSpans: [],
		newChangeSpans: [],
		oldChangeSpans: [],
		syntaxSpans: [],
		newSyntaxSpans: [],
		oldSyntaxSpans: [],
	};
}
