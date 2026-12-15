import { useSyncExternalStore } from "react";

type Message = { title: string; body: string };
export type CommitDraft = {
	closing?: boolean;
	normal: Message;
	amend: ReadonlyMap<string, Message & { hash: string }> | null;
	pending: symbol | null;
	error: string | null;
};

const blank = { title: "", body: "" };
const empty: CommitDraft = {
	normal: blank,
	amend: null,
	pending: null,
	error: null,
};
const drafts = new Map<string, CommitDraft>();
const listeners = new Map<string, Set<() => void>>();

export function getCommitDraft(id: string) {
	return drafts.get(id) ?? empty;
}

function publish(id: string, value: CommitDraft) {
	if (
		!value.closing &&
		!value.pending &&
		!value.error &&
		!value.normal.title &&
		!value.normal.body &&
		!value.amend
	)
		drafts.delete(id);
	else drafts.set(id, value);
	for (const notify of listeners.get(id) ?? []) notify();
}

export function clearCommitError(id: string) {
	const draft = getCommitDraft(id);
	if (draft.error && !draft.closing) publish(id, { ...draft, error: null });
}

export function forgetCommitDraft(id: string) {
	if (drafts.has(id)) publish(id, empty);
}

export function editCommitDraft(
	id: string,
	message: Message,
	hash?: string,
	reference = "HEAD",
) {
	const current = getCommitDraft(id);
	if (current.pending || current.closing) return;
	publish(
		id,
		hash
			? {
					...current,
					error: null,
					amend: new Map(current.amend).set(reference, { ...message, hash }),
				}
			: { ...current, error: null, normal: message },
	);
}

// Keep ownership of an in-flight command after its panel unmounts. A late
// response must never clear text typed after the tab was removed.
export function commitDraftSubmission(id: string, amending: string | false) {
	const token = Symbol();
	function update(change: (draft: CommitDraft) => CommitDraft) {
		const current = getCommitDraft(id);
		if (current.pending === token) publish(id, change(current));
	}
	return {
		setIsCommitting(value: boolean) {
			if (value)
				publish(id, { ...getCommitDraft(id), pending: token, error: null });
			else update((current) => ({ ...current, pending: null }));
		},
		onError(error: string) {
			update((current) => ({ ...current, error }));
		},
		onCommitted() {
			update((current) => {
				if (!amending) return { ...current, normal: blank };
				const remaining = new Map(current.amend);
				remaining.delete(amending);
				return { ...current, amend: remaining.size ? remaining : null };
			});
		},
	};
}

export function hasCommitDraft(draft: CommitDraft) {
	return Boolean(draft.normal.title || draft.normal.body || draft.amend);
}

export async function withRepositoryClose<T>(
	id: string,
	confirmed: CommitDraft | undefined,
	remove: () => Promise<T>,
) {
	const draft = getCommitDraft(id);
	if (draft.pending)
		throw new Error(
			"Wait for the commit to finish before closing this repository.",
		);
	if (draft.closing) throw new Error("This repository is already closing.");
	if (hasCommitDraft(draft) && confirmed !== draft)
		throw new Error(
			"Review the unsent commit draft before removing this repository.",
		);
	const closing = { ...draft, closing: true };
	publish(id, closing);
	try {
		return await remove();
	} finally {
		if (getCommitDraft(id) === closing) publish(id, draft);
	}
}

// A tab only needs to re-render when its close action changes, not for every keystroke.
export function useRepositoryCloseStatus(id: string) {
	return useDraftSnapshot(id, (draft) => {
		if (draft.closing) return "closing";
		if (draft.pending) return "committing";
		return hasCommitDraft(draft) ? "draft" : "empty";
	});
}

export function useCommitDraft(id: string) {
	return useDraftSnapshot(id, (draft) => draft);
}

function useDraftSnapshot<T>(id: string, select: (draft: CommitDraft) => T) {
	return useSyncExternalStore(
		(notify) => {
			let subscribers = listeners.get(id);
			if (!subscribers) {
				subscribers = new Set();
				listeners.set(id, subscribers);
			}
			subscribers.add(notify);
			return () => {
				subscribers.delete(notify);
				if (!subscribers.size) listeners.delete(id);
			};
		},
		() => select(getCommitDraft(id)),
	);
}
