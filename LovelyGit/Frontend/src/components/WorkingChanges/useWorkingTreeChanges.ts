import { useEffect, useLayoutEffect, useMemo, useRef, useState } from "react";
import { subscribeToRepositoryEvent } from "@/lib/repositoryEvents";
import { createWorkingTreeReload } from "./createWorkingTreeReload";
import {
	applyObservedWorkingTreeChanges,
	countObservedNewPaths,
	shouldApplyObservedWorkingTreeChanges,
} from "./OptimisticWorkingTreeChanges";
import { useWorkingTreePaging } from "./useWorkingTreePaging";
import { useWorkingTreePreload } from "./useWorkingTreePreload";
import type { WorkingTreeChangesState } from "./WorkingTreeChangesState";
import {
	getCachedWorkingTreeChanges,
	getInitialWorkingTreeChangesState,
	invalidateCachedWorkingTreeChanges,
} from "./workingTreeChangesCache";
import { invalidateWorkingTreeSummary } from "./workingTreeSummaryCache";

export function useWorkingTreeChanges(
	repositoryId: string | null,
	enabled: boolean,
) {
	const [initial] = useState(() =>
		getInitialWorkingTreeChangesState(repositoryId),
	);
	const [state, setState] = useState<WorkingTreeChangesState>(initial.state);
	const [isDirty, setIsDirty] = useState(false);
	const [summaryCount, setSummaryCount] = useState(
		initial.changes?.totalCount ?? 0,
	);
	const [hasSummaryLoaded, setHasSummaryLoaded] = useState(initial.isLoaded);
	const [isReloading, setIsReloading] = useState(false);
	const hasFreshChangesRef = useRef(initial.isLoaded);
	const previousRepositoryIdRef = useRef<string | null>(repositoryId);
	const { clear, loadInitial, paging } = useWorkingTreePaging(
		repositoryId,
		setState,
	);
	const coordinator = useMemo(
		() =>
			createWorkingTreeReload({
				repositoryId,
				clear,
				loadInitial,
				hasFreshChangesRef,
				setState,
				setHasSummaryLoaded,
				setIsDirty,
				setIsReloading,
				setSummaryCount,
			}),
		[repositoryId, clear, loadInitial],
	);

	useLayoutEffect(() => {
		if (previousRepositoryIdRef.current !== repositoryId) {
			const cachedChanges = repositoryId
				? getCachedWorkingTreeChanges(repositoryId)
				: null;
			previousRepositoryIdRef.current = repositoryId;
			setState(
				cachedChanges
					? { status: "loaded", changes: cachedChanges }
					: { status: "idle", changes: null },
			);
			setIsDirty(false);
			setIsReloading(false);
			setSummaryCount(cachedChanges?.totalCount ?? 0);
			setHasSummaryLoaded(cachedChanges !== null);
			hasFreshChangesRef.current = cachedChanges !== null;
		}

		return coordinator.activate();
	}, [repositoryId, coordinator]);

	useEffect(() => {
		if (!repositoryId || !enabled) return;
		let isActive = true;
		let isLoading = false;
		let reloadAgain = false;
		let reconcileTimer: number | null = null;
		const load = async () => {
			if (isLoading) {
				reloadAgain = true;
				return;
			}
			isLoading = true;
			try {
				do {
					reloadAgain = false;
					await coordinator.automatic().catch(() => undefined);
				} while (isActive && reloadAgain);
			} finally {
				isLoading = false;
			}
		};

		if (!hasFreshChangesRef.current) void load();
		const unsubscribe = subscribeToRepositoryEvent(
			repositoryId,
			"WorkingTreeChanged",
			(event) => {
				coordinator.invalidate();
				invalidateWorkingTreeSummary(repositoryId);
				invalidateCachedWorkingTreeChanges(repositoryId);
				hasFreshChangesRef.current = false;
				setIsDirty(true);
				const applyObserved = shouldApplyObservedWorkingTreeChanges(
					event.observedChanges,
				);
				if (applyObserved) {
					setState((current) => {
						const newPathCount = countObservedNewPaths(
							current.changes,
							event.observedChanges,
						);
						const changes = applyObservedWorkingTreeChanges(
							current.changes,
							event.observedChanges,
						);
						if (!changes) {
							return current;
						}

						setSummaryCount((count) => count + newPathCount);
						return { status: "loaded", changes };
					});
				}
				if (reconcileTimer != null) {
					window.clearTimeout(reconcileTimer);
				}

				reconcileTimer = applyObserved
					? window.setTimeout(() => void load(), 500)
					: window.setTimeout(() => void load(), 0);
			},
		);

		return () => {
			isActive = false;
			coordinator.cancelAutomatic();
			if (reconcileTimer != null) {
				window.clearTimeout(reconcileTimer);
			}

			unsubscribe();
		};
	}, [repositoryId, enabled, coordinator]);

	useWorkingTreePreload({
		clearPaging: clear,
		invalidate: coordinator.invalidate,
		enabled,
		hasFreshChangesRef,
		previousRepositoryIdRef,
		repositoryId,
		setHasSummaryLoaded,
		setIsDirty,
		setState,
		setSummaryCount,
	});

	return {
		...state,
		isDirty,
		isReloading,
		isSummaryLoaded: hasSummaryLoaded,
		totalCount: enabled
			? (state.changes?.totalCount ?? summaryCount)
			: summaryCount,
		paging,
		reload: coordinator.reload,
	};
}
