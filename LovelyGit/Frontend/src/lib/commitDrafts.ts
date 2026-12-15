import { useSyncExternalStore } from "react";

type Message = { title: string; body: string };
type Draft = {
	normal: Message;
	amend: (Message & { hash: string }) | null;
	pending: symbol | null;
	error: string | null;
};

const blank = { title: "", body: "" };
const empty: Draft = { normal: blank, amend: null, pending: null, error: null };
const drafts = new Map<string, Draft>();
const listeners = new Map<string, Set<() => void>>();

export function getCommitDraft(id: string) {
	return drafts.get(id) ?? empty;
}

function publish(id: string, value: Draft) {
	if (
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
	if (draft.error) publish(id, { ...draft, error: null });
}

export function forgetCommitDraft(id: string) {
	if (drafts.has(id)) publish(id, empty);
}

export function editCommitDraft(id: string, message: Message, hash?: string) {
	const current = getCommitDraft(id);
	if (current.pending) return;
	publish(
		id,
		hash
			? { ...current, error: null, amend: { ...message, hash } }
			: { ...current, error: null, normal: message },
	);
}

// Keep ownership of an in-flight command after its panel unmounts. A late
// response must never clear text typed after the tab was removed.
export function commitDraftSubmission(id: string, amending: boolean) {
	const token = Symbol();
	function update(change: (draft: Draft) => Draft) {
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
			update((current) =>
				amending ? { ...current, amend: null } : { ...current, normal: blank },
			);
		},
	};
}

export function useCommitDraft(id: string) {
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
		() => getCommitDraft(id),
	);
}
