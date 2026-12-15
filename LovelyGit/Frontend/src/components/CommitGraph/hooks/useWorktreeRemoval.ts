import { useLayoutEffect, useRef, useState } from "react";
import type {
	KnownGitRepository,
	RepositoryWorktreeItem,
} from "@/generated/types";
import { type CommitDraft, withRepositoryClose } from "@/lib/commitDrafts";

export type WorktreeOptions = {
	force?: boolean;
	lockReason?: string;
	confirmedDraft?: CommitDraft;
};
type Review = {
	source: string;
	worktree: RepositoryWorktreeItem;
	savedId: string | null;
};

function pathKey(path: string) {
	if (/^(?:[A-Za-z]:[\\/]|\\\\|\/\/)/.test(path))
		return path.replaceAll("\\", "/").replace(/\/+$/, "").toUpperCase();
	return path.replace(/\/+$/, "");
}

function savedId(repositories: KnownGitRepository[], path: string) {
	const key = pathKey(path);
	return (
		repositories.find((item) => item.path && pathKey(item.path) === key)?.id ??
		null
	);
}

export function reviewedHead(worktree: RepositoryWorktreeItem) {
	return worktree.branchName
		? `ref: refs/heads/${worktree.branchName}`
		: worktree.detachedHead;
}

export function useWorktreeRemoval(
	source: string | null,
	repositories: KnownGitRepository[],
) {
	const [review, setReview] = useState<Review | null>(null);
	const active = useRef<Review | null>(null);
	const [error, setError] = useState<string | null>(null);

	useLayoutEffect(() => {
		setReview(null);
		setError(null);
		return () => {
			if (active.current?.source === source) active.current = null;
		};
	}, [source]);

	function select(worktree: RepositoryWorktreeItem | null) {
		const next =
			worktree && source
				? { source, worktree, savedId: savedId(repositories, worktree.path) }
				: null;
		active.current = next;
		setReview(next);
		setError(null);
	}

	async function run(
		worktree: RepositoryWorktreeItem,
		options: WorktreeOptions,
		request: () => Promise<void>,
	) {
		if (
			!review ||
			review !== active.current ||
			review.source !== source ||
			review.worktree !== worktree
		)
			throw new Error(
				"Open the worktree removal dialog again to review this checkout.",
			);
		if (
			worktree.isMain ||
			worktree.isCurrent ||
			worktree.isLocked ||
			!reviewedHead(worktree)
		)
			throw new Error("Choose an unlocked linked worktree with a valid HEAD.");
		if (savedId(repositories, worktree.path) !== review.savedId)
			throw new Error("The saved tab changed. Reopen the removal dialog.");
		setError(null);
		if (review.savedId)
			await withRepositoryClose(
				review.savedId,
				options.confirmedDraft,
				request,
			);
		else await request();
		if (active.current === review) select(null);
	}

	function fail(message: string) {
		if (!review || active.current !== review) return false;
		setError(message);
		return true;
	}

	return {
		run,
		select,
		fail,
		error,
		savedId: review?.savedId ?? null,
		target: review?.worktree ?? null,
	};
}
