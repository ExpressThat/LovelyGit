import type { Dispatch, RefObject, SetStateAction } from "react";
import { loadWorkingTreeChangesForDisplay } from "./loadWorkingTreeChangesForDisplay";
import type { useWorkingTreePaging } from "./useWorkingTreePaging";
import {
	getWorkingTreeLoadErrorMessage,
	type WorkingTreeChangesState,
	type WorkingTreeReloadRequest,
} from "./WorkingTreeChangesState";
import { setCachedWorkingTreeChanges } from "./workingTreeChangesCache";
import { cacheCompleteWorkingTreeSummary } from "./workingTreeSummaryCache";

export function createWorkingTreeReload(options: ReloadOptions) {
	const { repositoryId, clear, loadInitial } = options;
	let active = false;
	let request: WorkingTreeReloadRequest | null = null;
	let currentId: symbol | null = null;

	function load(automatic: boolean): Promise<void> {
		if (!repositoryId || !active) return Promise.resolve();
		if (request) return request.promise;

		if (automatic) {
			options.setState((current) =>
				current.changes
					? { status: "loaded", changes: current.changes }
					: { status: "loading", changes: null },
			);
		} else options.setIsReloading(true);

		const id = Symbol();
		currentId = id;
		const isCurrent = () => active && currentId === id;
		const promise: Promise<void> = loadWorkingTreeChangesForDisplay(
			repositoryId,
			(target) => loadInitial(target, isCurrent),
			(changes) => {
				if (isCurrent()) options.setState({ status: "loaded", changes });
			},
			isCurrent,
		)
			.then(({ changes, isPaged }) => {
				if (!isCurrent()) return;
				if (!isPaged) clear();
				options.setState({ status: "loaded", changes });
				options.setSummaryCount(changes.totalCount);
				cacheCompleteWorkingTreeSummary(
					repositoryId,
					changes.totalCount,
					isPaged,
				);
				setCachedWorkingTreeChanges(repositoryId, changes);
				options.setIsDirty(false);
				options.setHasSummaryLoaded(true);
				options.hasFreshChangesRef.current = true;
			})
			.catch((error: unknown) => {
				if (!isCurrent()) return;
				options.setState((current) => ({
					status: "error",
					changes: current.changes,
					message: getWorkingTreeLoadErrorMessage(error),
				}));
				throw error;
			})
			.finally(() => {
				if (!isCurrent()) return;
				request = null;
				if (!automatic) options.setIsReloading(false);
			});
		request = { promise, automatic };
		return promise;
	}

	return {
		activate() {
			active = true;
			return () => {
				active = false;
				currentId = null;
				request = null;
			};
		},
		invalidate() {
			if (request && !request.automatic) options.setIsReloading(false);
			currentId = null;
			request = null;
		},
		cancelAutomatic() {
			if (request?.automatic) {
				currentId = null;
				request = null;
			}
		},
		automatic: () => load(true),
		reload: () => load(false),
	};
}

type Setter<T> = Dispatch<SetStateAction<T>>;
type ReloadOptions = {
	hasFreshChangesRef: RefObject<boolean>;
	repositoryId: string | null;
	clear: ReturnType<typeof useWorkingTreePaging>["clear"];
	loadInitial: ReturnType<typeof useWorkingTreePaging>["loadInitial"];
	setHasSummaryLoaded: Setter<boolean>;
	setIsDirty: Setter<boolean>;
	setIsReloading: Setter<boolean>;
	setState: Setter<WorkingTreeChangesState>;
	setSummaryCount: Setter<number>;
};
