import { useLayoutEffect, useRef, useState } from "react";
import type {
	HeadCommitMessageResponse,
	WorkingTreeChangesResponse,
} from "@/generated/types";
import {
	clearCommitError,
	commitDraftSubmission,
	editCommitDraft,
	getCommitDraft,
	useCommitDraft,
} from "@/lib/commitDrafts";
import { useSetting } from "@/lib/settings/settingsStore";
import {
	commitStagedChanges,
	loadHeadCommitMessage,
} from "./WorkingChangesPanelCommands";

export function useCommitComposer(
	repositoryId: string,
	changes: WorkingTreeChangesResponse | null,
	onCommitSuccess: () => Promise<void> | void,
	setActionError: (error: string | null) => void,
	setSelectedKeys: (keys: Set<string>) => void,
) {
	const draft = useCommitDraft(repositoryId);
	const signByDefault = useSetting("SignCommitsByDefault");
	const [sign, setSign] = useState<boolean | null>(null);
	const [preview, setPreview] = useState<HeadCommitMessageResponse | null>(
		null,
	);
	const [loading, setLoading] = useState(false);
	const generation = useRef(0);
	const activeRepository = useRef<string | null>(null);

	useLayoutEffect(() => {
		activeRepository.current = repositoryId;
		setPreview(null);
		setLoading(false);
		setSign(null);
		setActionError(null);
		return () => {
			activeRepository.current = null;
			generation.current++;
		};
	}, [repositoryId, setActionError]);

	function currentMessage(state: typeof draft) {
		if (!preview) return state.normal;
		const saved = state.amend?.get(preview.headReference);
		return saved?.hash === preview.hash ? saved : preview;
	}
	const active = currentMessage(draft);
	function edit(field: "body" | "title", value: string) {
		if (activeRepository.current !== repositoryId) return;
		const source = currentMessage(getCommitDraft(repositoryId));
		editCommitDraft(
			repositoryId,
			{ title: source.title, body: source.body, [field]: value },
			preview?.hash,
			preview?.headReference,
		);
	}
	async function toggleAmend(enabled: boolean) {
		const request = ++generation.current;
		clearCommitError(repositoryId);
		setActionError(null);
		setLoading(enabled);
		if (!enabled) {
			setPreview(null);
			return;
		}
		try {
			const message = await loadHeadCommitMessage(repositoryId);
			if (request === generation.current) setPreview(message);
		} catch (error) {
			if (request === generation.current)
				setActionError(
					error instanceof Error
						? error.message
						: "Failed to load the last commit message.",
				);
		} finally {
			if (request === generation.current) setLoading(false);
		}
	}

	async function submit() {
		if (
			activeRepository.current !== repositoryId ||
			loading ||
			draft.pending ||
			draft.closing ||
			getCommitDraft(repositoryId) !== draft
		)
			return;
		const request = generation.current;
		const submission = commitDraftSubmission(
			repositoryId,
			preview?.headReference ?? false,
		);
		await commitStagedChanges({
			amend: Boolean(preview),
			expectedHeadHash: preview?.hash ?? null,
			expectedHeadReference: preview?.headReference ?? null,
			changes,
			commitTitle: active.title,
			commitBody: active.body,
			repositoryId,
			sign: sign ?? signByDefault,
			onCommitSuccess,
			setIsCommitting: submission.setIsCommitting,
			onCommitted: () => {
				submission.onCommitted();
				if (request !== generation.current) return;
				setPreview(null);
				setSelectedKeys(new Set());
			},
			setActionError: (error) => {
				if (error && getCommitDraft(repositoryId).pending) {
					submission.onError(error);
				} else if (request === generation.current) setActionError(error);
			},
		});
	}

	return {
		commitError: draft.error,
		commitTitle: active.title,
		commitBody: active.body,
		commitStagedChanges: submit,
		setCommitTitle: (value: string) => edit("title", value),
		setCommitBody: (value: string) => edit("body", value),
		isCommitting: Boolean(draft.pending),
		isClosing: Boolean(draft.closing),
		isAmending: Boolean(preview),
		amendPreview: preview,
		isLoadingAmendMessage: loading,
		isSigningCommit: sign ?? signByDefault,
		setIsSigningCommit: setSign,
		toggleAmend,
		restoreCommitDraft: (title: string, body: string) => {
			if (activeRepository.current !== repositoryId) return;
			setPreview(null);
			editCommitDraft(repositoryId, { title, body });
		},
	};
}
