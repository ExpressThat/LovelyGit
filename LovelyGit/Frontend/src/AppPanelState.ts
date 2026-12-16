import type {
	CommitChangedFile,
	WorkingTreeChangedFile,
} from "./generated/types";

export type CommitFileSelection = CommitChangedFile & {
	hasLineStats?: boolean;
};

export type DetailsPanelState =
	| {
			commitHash: string;
			kind: "commit";
			parentIndex?: number;
			selectedFile?: CommitFileSelection;
	  }
	| {
			kind: "workingChanges";
			selectedFile?: WorkingTreeChangedFile;
	  };

export type CommitDetailsPanelState = Extract<
	DetailsPanelState,
	{ kind: "commit" }
>;

export function commitDetailsPanel(
	commitHash: string,
	parentIndex?: number,
	selectedFile?: CommitFileSelection,
): CommitDetailsPanelState {
	return { commitHash, kind: "commit", parentIndex, selectedFile };
}

export function panelTitle(panel: DetailsPanelState | null) {
	if (panel?.kind === "commit") {
		return "Commit Details";
	}
	if (panel?.kind === "workingChanges") {
		return "Working Changes";
	}
	return "Details";
}
