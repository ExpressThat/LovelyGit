import {
	type Dispatch,
	type SetStateAction,
	useCallback,
	useLayoutEffect,
	useRef,
	useState,
} from "react";
import type { WorkingTreeChangesPageResponse as Page } from "@/generated/types";
import { loadWorkingTreeChangesPage } from "./WorkingTreeChangesRequests";
import {
	getWorkingTreeLoadErrorMessage,
	type WorkingTreeChangesState,
} from "./WorkingTreeChangesState";
import {
	createPagedWorkingTreeChanges,
	mergeWorkingTreePage,
	totalCount,
	type WorkingTreePageGroup,
	type WorkingTreePagingState,
} from "./WorkingTreePaging";

export function useWorkingTreePaging(
	repositoryId: string | null,
	setState: Dispatch<SetStateAction<WorkingTreeChangesState>>,
) {
	const [details, setDetails] = useState<PagingDetails | null>(null);
	const [isLoading, setIsLoading] = useState(false);
	const sessionRef = useRef<Session | null>(null);

	const clear = useCallback(() => {
		sessionRef.current = repositoryId
			? { repositoryId, requests: new Map() }
			: null;
		setDetails(null);
		setIsLoading(false);
	}, [repositoryId]);

	useLayoutEffect(() => {
		clear();
		return () => {
			sessionRef.current = null;
		};
	}, [clear]);

	const loadInitial = useCallback(
		async (target: string, isCurrent?: () => boolean) => {
			const owner = sessionRef.current;
			if (!owner || owner.repositoryId !== target) throw superseded();
			const request = Symbol();
			owner.initial = request;
			owner.requests.clear();
			setIsLoading(false);
			function ensureCurrent() {
				if (
					(isCurrent && !isCurrent()) ||
					sessionRef.current !== owner ||
					owner?.initial !== request
				)
					throw superseded();
			}
			try {
				const working = await loadWorkingTreeChangesPage(
					target,
					"Working",
					0,
					null,
				);
				ensureCurrent();
				if (
					!working?.snapshotId ||
					working.group !== "Working" ||
					working.offset !== 0
				)
					throw new Error("Working-tree page was unavailable.");
				const next = detailsFromPage(working);
				let staged: Page | null = null;
				if (working.stagedCount > 0) {
					staged =
						(await loadWorkingTreeChangesPage(
							target,
							"Staged",
							0,
							working.snapshotId,
						)) ?? null;
					ensureCurrent();
					if (!matches(staged, next, "Staged", 0))
						throw new Error("Staged working-tree page was unavailable.");
				}
				owner.snapshotId = working.snapshotId;
				setDetails(next);
				return createPagedWorkingTreeChanges(working, staged);
			} finally {
				if (owner.initial === request) owner.initial = undefined;
			}
		},
		[],
	);

	async function loadPage(group: WorkingTreePageGroup, offset: number) {
		const owner = sessionRef.current;
		if (
			!details ||
			!owner ||
			owner.initial ||
			owner.repositoryId !== repositoryId ||
			owner.snapshotId !== details.snapshotId
		)
			return;
		const request = Symbol();
		owner.requests.set(group, request);
		const isCurrent = () =>
			sessionRef.current === owner && owner.requests.get(group) === request;
		setIsLoading(true);
		try {
			const page = await loadWorkingTreeChangesPage(
				owner.repositoryId,
				group,
				offset,
				details.snapshotId,
			);
			if (!isCurrent()) return;
			if (!matches(page, details, group, offset))
				throw new Error(
					"Working-tree page no longer matches this snapshot. Refresh to try again.",
				);
			setState((state) =>
				state.changes
					? {
							status: "loaded",
							changes: mergeWorkingTreePage(state.changes, page),
						}
					: state,
			);
			setDetails((value) =>
				value?.snapshotId === page.snapshotId
					? {
							...value,
							stagedOffset: group === "Staged" ? offset : value.stagedOffset,
							workingOffset: group === "Working" ? offset : value.workingOffset,
						}
					: value,
			);
		} catch (error: unknown) {
			if (isCurrent())
				setState((state) => ({
					status: "error",
					changes: state.changes,
					message: getWorkingTreeLoadErrorMessage(error),
				}));
		} finally {
			if (isCurrent()) {
				owner.requests.delete(group);
				setIsLoading(owner.requests.size > 0);
			}
		}
	}

	const paging: WorkingTreePagingState | null = details
		? { ...details, isLoading, loadPage }
		: null;
	return { loadInitial, paging, clear };
}

type Session = {
	repositoryId: string;
	initial?: symbol;
	snapshotId?: string;
	requests: Map<WorkingTreePageGroup, symbol>;
};

function superseded() {
	return new Error(
		"Repository or snapshot changed while loading working changes.",
	);
}

function matches(
	page: Page | null | undefined,
	details: PagingDetails,
	group: WorkingTreePageGroup,
	offset: number,
): page is Page {
	return (
		!!page &&
		page.snapshotId === details.snapshotId &&
		page.group === group &&
		page.offset === offset &&
		page.stagedCount === details.stagedCount &&
		page.workingCount === details.workingCount &&
		page.unmergedCount === details.unmergedCount
	);
}

function detailsFromPage(page: Page) {
	return {
		snapshotId: page.snapshotId,
		stagedCount: page.stagedCount,
		stagedOffset: 0,
		totalCount: totalCount(page),
		unmergedCount: page.unmergedCount,
		workingCount: page.workingCount,
		workingOffset: 0,
	};
}

type PagingDetails = Omit<WorkingTreePagingState, "isLoading" | "loadPage">;
