import { useEffect, useRef, useState } from "react";
import type { RepositoryRefsResponse } from "@/generated/types";
import { subscribeToRepositoryEvent } from "@/lib/repositoryEvents";
import {
	getCachedRepositoryRefs,
	loadRepositoryRefs,
	setCachedRepositoryRefs,
} from "@/lib/repositoryRefsCache";
import {
	withBranchUpstream,
	withLocalBranchChange,
} from "../utils/refMetadata";

type RepositoryRefsState =
	| { status: "idle"; refs: null; message?: string }
	| { status: "loading"; refs: RepositoryRefsResponse | null; message?: string }
	| { status: "loaded"; refs: RepositoryRefsResponse }
	| { status: "error"; refs: null; message: string };

export const CACHED_REFS_REFRESH_DELAY_MS = 3_000;

export function useRepositoryRefs(
	repositoryId: string | null,
	refreshToken: number,
) {
	const [invalidationToken, setInvalidationToken] = useState(0);
	const loadKey = `${refreshToken}:${invalidationToken}`;
	const [state, setState] = useState<RepositoryRefsState>({
		status: "idle",
		refs: null,
	});
	const previousRepositoryIdRef = useRef<string | null>(null);

	useEffect(() => {
		return subscribeToRepositoryEvent(
			repositoryId,
			"CommitGraphChanged",
			() => {
				setInvalidationToken((token) => token + 1);
			},
		);
	}, [repositoryId]);

	useEffect(() => {
		const repositoryChanged = previousRepositoryIdRef.current !== repositoryId;
		previousRepositoryIdRef.current = repositoryId;
		if (!repositoryId) {
			setState({ status: "idle", refs: null });
			return;
		}

		let isActive = true;
		let refreshTimer: number | null = null;
		const activeLoadKey = loadKey;
		const cached = repositoryChanged
			? getCachedRepositoryRefs(repositoryId)
			: null;
		let newerWorktrees: RepositoryRefsResponse["worktrees"] | undefined;
		const unsubscribe = subscribeToRepositoryEvent(
			repositoryId,
			"WorktreesChanged",
			({ worktrees }) => {
				if (!isActive) return;
				newerWorktrees = worktrees;
				const previous = getCachedRepositoryRefs(repositoryId);
				if (previous)
					setCachedRepositoryRefs(repositoryId, { ...previous, worktrees });
				setState((current) =>
					current.refs
						? { ...current, refs: { ...current.refs, worktrees } }
						: current,
				);
			},
		);
		const load = () => {
			newerWorktrees = undefined;
			loadRepositoryRefs(repositoryId, true)
				.then((refs) => {
					if (isActive && activeLoadKey === loadKey) {
						// A sibling can change while the full refs payload is in flight.
						const latest = newerWorktrees
							? { ...refs, worktrees: newerWorktrees }
							: refs;
						if (latest !== refs) setCachedRepositoryRefs(repositoryId, latest);
						setState({ status: "loaded", refs: latest });
					}
				})
				.catch((error) => {
					const message =
						error instanceof Error && error.message.trim()
							? error.message
							: "Failed to load refs.";
					if (isActive && activeLoadKey === loadKey) {
						setState({ status: "error", refs: null, message });
					}
				});
		};
		if (cached) {
			setState({ status: "loaded", refs: cached });
			refreshTimer = window.setTimeout(load, CACHED_REFS_REFRESH_DELAY_MS);
		} else {
			setState((current) => ({
				status: "loading",
				refs: repositoryChanged ? null : current.refs,
				message:
					!repositoryChanged && current.status === "error"
						? current.message
						: undefined,
			}));
			load();
		}

		return () => {
			isActive = false;
			unsubscribe();
			if (refreshTimer != null) window.clearTimeout(refreshTimer);
		};
	}, [repositoryId, loadKey]);

	const updateBranchUpstream = (
		branchName: string,
		upstreamName: string | null,
	) => {
		setState((current) => {
			if (!current.refs || !repositoryId) return current;
			const refs = withBranchUpstream(current.refs, branchName, upstreamName);
			setCachedRepositoryRefs(repositoryId, refs);
			return { ...current, refs };
		});
	};
	const updateWorktreeLock = (
		path: string,
		isLocked: boolean,
		lockReason: string,
	) => {
		setState((current) => {
			if (!current.refs || !repositoryId) return current;
			const index = current.refs.worktrees.findIndex(
				(worktree) => worktree.path === path,
			);
			if (index < 0) return current;
			const worktrees = current.refs.worktrees.slice();
			worktrees[index] = { ...worktrees[index], isLocked, lockReason };
			const refs = { ...current.refs, worktrees };
			setCachedRepositoryRefs(repositoryId, refs);
			return { ...current, refs };
		});
	};
	const removeWorktree = (path: string) => {
		setState((current) => {
			if (!current.refs || !repositoryId) return current;
			const worktrees = current.refs.worktrees.filter(
				(worktree) => worktree.path !== path,
			);
			if (worktrees.length === current.refs.worktrees.length) return current;
			const refs = { ...current.refs, worktrees };
			setCachedRepositoryRefs(repositoryId, refs);
			return { ...current, refs };
		});
	};
	const updateLocalBranch = (oldName: string, newName: string | null) => {
		setState((current) => {
			if (!current.refs || !repositoryId) return current;
			const refs = withLocalBranchChange(current.refs, oldName, newName);
			if (refs === current.refs) return current;
			setCachedRepositoryRefs(repositoryId, refs);
			return { ...current, refs };
		});
	};
	const refresh = () => setInvalidationToken((token) => token + 1);

	return {
		...state,
		refresh,
		removeWorktree,
		updateBranchUpstream,
		updateLocalBranch,
		updateWorktreeLock,
	};
}
