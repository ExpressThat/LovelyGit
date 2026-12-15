import {
	startTransition,
	useEffect,
	useEffectEvent,
	useLayoutEffect,
	useRef,
	useState,
} from "react";
import { sendRequestWithResponse } from "@/lib/commands";
import { subscribeToRepositoryEvent } from "@/lib/repositoryEvents";
import { useSetting } from "@/lib/settings/settingsStore";
import {
	activateCommitGraphSession,
	type CommitGraphState,
	deferCachedCommitGraphRefresh,
	session,
	updateLocalBranchRefInSession,
} from "./commitGraphSession";
import { applyCommitGraphResponse } from "./commitGraphSessionUpdates";

const PAGE_SIZE = 128;
const PREFETCH_ROWS = 32;

export function useCommitGraphData(externalRefreshToken = 0) {
	const repositoryId = useSetting("CurrentGitRepositoryId");
	const [graphInvalidation, setGraphInvalidation] = useState(0);
	const lifecycle = useRef({ externalRefreshToken, graphInvalidation });
	const [state, setState] = useState(readSessionState);

	useEffect(
		() =>
			subscribeToRepositoryEvent(repositoryId, "CommitGraphChanged", () =>
				setGraphInvalidation((generation) => generation + 1),
			),
		[repositoryId],
	);

	useLayoutEffect(() => {
		const changed = session.repositoryId !== repositoryId;
		const previous = lifecycle.current;
		lifecycle.current = { externalRefreshToken, graphInvalidation };
		if (changed) {
			activateCommitGraphSession(repositoryId);
		} else if (
			previous.externalRefreshToken !== externalRefreshToken ||
			previous.graphInvalidation !== graphInvalidation
		) {
			// Keep the last snapshot visible until a valid replacement arrives.
			session.generation++;
			session.error = null;
			session.hasMore = true;
			session.loadedRowCount = 0;
			session.nextCursor = null;
		}
		const owner = session;
		setState(readSessionState());
		if (!repositoryId) return;
		const load = () => void loadRange(repositoryId, setState);
		const defer = changed && owner.rows.length > 0;
		const cancel = defer ? deferCachedCommitGraphRefresh(load) : undefined;
		if (!defer) load();

		return () => {
			cancel?.();
			// A new mount can use the same repository and the same session object.
			owner.generation++;
			owner.loading = false;
		};
	}, [repositoryId, externalRefreshToken, graphInvalidation]);

	const ensureRangeLoaded = useEffectEvent(
		(startIndex: number, endIndex: number) => {
			if (session.repositoryId !== repositoryId || endIndex < startIndex)
				return;
			session.requestedEnd = endIndex;
			void loadRange(repositoryId, setState);
		},
	);

	const retry = () => {
		if (session.repositoryId !== repositoryId) return;
		if (session.error) {
			void loadRange(repositoryId, setState, true);
		} else if (session.unavailableCommitHash && !state.isRetrying) {
			// A newly restored parent can change all later row offsets and lanes.
			setGraphInvalidation((value) => value + 1);
		}
	};
	const updateLocalBranchRef = (oldName: string, newName: string | null) => {
		if (
			session.repositoryId === repositoryId &&
			updateLocalBranchRefInSession(oldName, newName)
		) {
			setState(readSessionState());
		}
	};
	return { ...state, ensureRangeLoaded, retry, updateLocalBranchRef };
}

async function loadRange(
	repositoryId: string | null,
	publish: (state: CommitGraphState) => void,
	retry = false,
) {
	const owner = session;
	const generation = owner.generation;
	const current = () => owner === session && owner.generation === generation;
	if (
		!repositoryId ||
		owner.repositoryId !== repositoryId ||
		owner.loading ||
		(owner.error && !retry)
	)
		return;
	if (
		!owner.hasMore ||
		(!retry && owner.loadedRowCount >= owner.requestedEnd + PREFETCH_ROWS)
	)
		return;

	owner.loading = true;
	if (retry) publish(readSessionState());
	try {
		// A retry always reads the failed page once. Continue prefetching only
		// while the latest viewport still needs additional pages.
		do {
			const response = await sendRequestWithResponse({
				commandType: "CommitGraph",
				arguments: {
					knownRepositoryId: repositoryId,
					cursor: owner.nextCursor,
					limit: PAGE_SIZE,
				},
			});
			if (!current()) return;
			if (!response) throw new Error("No response from the history reader.");
			applyCommitGraphResponse(
				response,
				owner.requestedEnd + PREFETCH_ROWS,
				PAGE_SIZE,
			);
			owner.error = null;
			startTransition(() => publish(readSessionState()));
		} while (
			owner.hasMore &&
			owner.loadedRowCount < owner.requestedEnd + PREFETCH_ROWS
		);
	} catch (error) {
		if (!current()) return;
		owner.error =
			error instanceof Error && error.message.trim()
				? error.message
				: "Failed to load commit graph";
		owner.loading = false;
		publish(readSessionState());
	} finally {
		if (current()) owner.loading = false;
	}
}

function readSessionState(): CommitGraphState {
	const isInitialLoading = Boolean(
		session.repositoryId &&
			!session.error &&
			!session.unavailableCommitHash &&
			session.hasMore &&
			!session.rows.length,
	);
	return {
		currentBranchName: session.currentBranchName,
		error: session.error,
		isInitialLoading,
		unavailableCommitHash: session.unavailableCommitHash,
		isRetrying: session.error
			? session.loading
			: Boolean(
					session.unavailableCommitHash &&
						session.hasMore &&
						session.loadedRowCount === 0,
				),
		laneCount: session.laneCount,
		remotePrefixes: session.remotePrefixes,
		remoteRepositoryUrl: session.remoteRepositoryUrl,
		refRowsByHash: session.refRowsByHash,
		rows: session.rows,
		totalRows: session.error
			? session.rows.length
			: session.hasMore
				? Math.min(
						session.totalRows || PAGE_SIZE,
						session.rows.length + PAGE_SIZE,
					)
				: session.totalRows,
	};
}
