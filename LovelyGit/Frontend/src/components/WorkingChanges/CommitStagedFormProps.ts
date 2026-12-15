import type { Ref } from "react";
import type { HeadCommitMessageResponse } from "@/generated/types";

export type CommitStagedFormProps = {
	canCommit: boolean;
	commitBody: string;
	commitTitle: string;
	isBusy: boolean;
	isExpanded?: boolean;
	amendPreview: Pick<
		HeadCommitMessageResponse,
		"hash" | "headReference"
	> | null;
	isCommitting: boolean;
	isLoadingAmendMessage: boolean;
	isSigningCommit: boolean;
	onAmendChange: (enabled: boolean) => void;
	onCommit: () => void;
	onCommitBodyChange: (value: string) => void;
	onCommitTitleChange: (value: string) => void;
	onExpandedChange?: (expanded: boolean) => void;
	onSigningChange: (enabled: boolean) => void;
	onUndo: () => void;
	repositoryId: string;
	stagedCount?: number;
	undoButtonRef?: Ref<HTMLButtonElement>;
};
