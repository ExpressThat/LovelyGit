import {
	type Dispatch,
	type RefObject,
	type SetStateAction,
	useEffect,
	useRef,
} from "react";
import { subscribeToRepositoryEvent } from "@/lib/repositoryEvents";
import {
	applyObservedWorkingTreeChanges,
	shouldApplyObservedWorkingTreeChanges,
} from "./OptimisticWorkingTreeChanges";
import {
	loadWorkingTreeChangeSummary,
	loadWorkingTreeChanges,
} from "./WorkingTreeChangesRequests";
import type { WorkingTreeChangesState } from "./WorkingTreeChangesState";
import {
	invalidateCachedWorkingTreeChanges,
	setCachedWorkingTreeChanges,
} from "./workingTreeChangesCache";
import {
	cacheCompleteWorkingTreeSummary,
	getCachedWorkingTreeSummary,
	invalidateWorkingTreeSummary,
	setCachedWorkingTreeSummary,
} from "./workingTreeSummaryCache";

export const BACKGROUND_FULL_PRELOAD_DELAY_MS = 1_500;
export const CACHED_SUMMARY_REFRESH_DELAY_MS = 500;

export function useWorkingTreePreload({
	clearPaging,
	invalidate,
	enabled,
	hasFreshChangesRef,
	previousRepositoryIdRef,
	repositoryId,
	setHasSummaryLoaded,
	setIsDirty,
	setState,
	setSummaryCount,
}: PreloadOptions) {
	const reloadTimerRef = useRef<number | null>(null);
	useEffect(() => {
		if (!repositoryId || enabled) return;

		let active = true;
		const isCurrent = () =>
			active && previousRepositoryIdRef.current === repositoryId;
		let isLoading = false;
		let fullLoadTimer: number | null = null;
		let reloadAgain = false;
		let invalidationGeneration = 0;
		const loadSummary = async () => {
			if (isLoading) {
				reloadAgain = true;
				return;
			}

			isLoading = true;
			const loadGeneration = invalidationGeneration;
			try {
				const summary = await loadWorkingTreeChangeSummary(repositoryId, true);
				if (!isCurrent() || loadGeneration !== invalidationGeneration) {
					reloadAgain = true;
					return;
				}
				setSummaryCount(summary.totalCount);
				setCachedWorkingTreeSummary(repositoryId, summary);
				setIsDirty(false);
				setHasSummaryLoaded(true);
				if (!summary.isComplete) {
					fullLoadTimer = window.setTimeout(async () => {
						fullLoadTimer = null;
						if (!isCurrent() || loadGeneration !== invalidationGeneration) {
							return;
						}
						isLoading = true;
						try {
							if (!summary.shouldPreloadChanges) {
								const completeSummary = await loadWorkingTreeChangeSummary(
									repositoryId,
									false,
								);
								if (!isCurrent() || loadGeneration !== invalidationGeneration) {
									reloadAgain = true;
									return;
								}
								setSummaryCount(completeSummary.totalCount);
								// The full count only measures edits. Keep the index-size decision.
								setCachedWorkingTreeSummary(repositoryId, {
									...completeSummary,
									shouldPreloadChanges: false,
								});
								setIsDirty(false);
								setHasSummaryLoaded(true);
								return;
							}
							const changes = await loadWorkingTreeChanges(
								repositoryId,
								undefined,
								isCurrent,
							);
							if (!isCurrent() || loadGeneration !== invalidationGeneration) {
								reloadAgain = true;
								return;
							}
							setSummaryCount(changes.totalCount);
							cacheCompleteWorkingTreeSummary(repositoryId, changes.totalCount);
							if (setCachedWorkingTreeChanges(repositoryId, changes)) {
								clearPaging();
								setState({ status: "loaded", changes });
								hasFreshChangesRef.current = true;
							}
						} catch {
							if (isCurrent()) {
								setIsDirty(true);
								setHasSummaryLoaded(false);
							}
						} finally {
							isLoading = false;
							if (isCurrent() && reloadAgain) {
								reloadAgain = false;
								scheduleLoad();
							}
						}
					}, BACKGROUND_FULL_PRELOAD_DELAY_MS);
				}
			} catch {
				if (isCurrent()) {
					setIsDirty(true);
					setHasSummaryLoaded(false);
				}
			} finally {
				isLoading = false;
				if (isCurrent() && reloadAgain) {
					reloadAgain = false;
					scheduleLoad();
				}
			}
		};

		const scheduleLoad = (delay = 150) => {
			if (reloadTimerRef.current != null) clearTimeout(reloadTimerRef.current);
			if (fullLoadTimer != null) {
				clearTimeout(fullLoadTimer);
				fullLoadTimer = null;
			}
			reloadTimerRef.current = window.setTimeout(() => {
				reloadTimerRef.current = null;
				void loadSummary();
			}, delay);
		};

		const cached = getCachedWorkingTreeSummary(repositoryId);
		if (cached) {
			setSummaryCount(cached.totalCount);
			setIsDirty(false);
			setHasSummaryLoaded(true);
			if (!cached.isComplete) {
				scheduleLoad(CACHED_SUMMARY_REFRESH_DELAY_MS);
			}
		} else {
			void loadSummary();
		}
		const unsubscribe = subscribeToRepositoryEvent(
			repositoryId,
			"WorkingTreeChanged",
			(event) => {
				invalidationGeneration++;
				invalidate();
				invalidateCachedWorkingTreeChanges(repositoryId);
				invalidateWorkingTreeSummary(repositoryId);
				hasFreshChangesRef.current = false;
				setIsDirty(true);
				if (shouldApplyObservedWorkingTreeChanges(event.observedChanges)) {
					setState((current) => {
						const changes = applyObservedWorkingTreeChanges(
							current.changes,
							event.observedChanges,
						);
						if (!changes) return current;
						setSummaryCount(changes.totalCount);
						return { status: "loaded", changes };
					});
				}
				scheduleLoad();
			},
		);

		return () => {
			active = false;
			if (fullLoadTimer != null) clearTimeout(fullLoadTimer);
			if (reloadTimerRef.current != null) {
				clearTimeout(reloadTimerRef.current);
				reloadTimerRef.current = null;
			}
			unsubscribe();
		};
	}, [
		clearPaging,
		invalidate,
		enabled,
		hasFreshChangesRef,
		previousRepositoryIdRef,
		repositoryId,
		setHasSummaryLoaded,
		setIsDirty,
		setState,
		setSummaryCount,
	]);
}

type StateSetter<T> = Dispatch<SetStateAction<T>>;
type PreloadOptions = {
	clearPaging: () => void;
	invalidate: () => void;
	enabled: boolean;
	hasFreshChangesRef: RefObject<boolean>;
	previousRepositoryIdRef: RefObject<string | null>;
	repositoryId: string | null;
	setHasSummaryLoaded: StateSetter<boolean>;
	setIsDirty: StateSetter<boolean>;
	setState: StateSetter<WorkingTreeChangesState>;
	setSummaryCount: StateSetter<number>;
};
