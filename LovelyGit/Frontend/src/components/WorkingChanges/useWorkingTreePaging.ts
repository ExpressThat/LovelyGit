import {
	type Dispatch,
	type SetStateAction,
	useCallback,
	useEffect,
	useRef,
	useState,
} from "react";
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
	const detailsRef = useRef<PagingDetails | null>(null);
	const repositoryRef = useRef(repositoryId);
	const resetRepositoryRef = useRef(repositoryId);
	repositoryRef.current = repositoryId;

	useEffect(() => {
		if (resetRepositoryRef.current === repositoryId) return;
		resetRepositoryRef.current = repositoryId;
		detailsRef.current = null;
		setDetails(null);
		setIsLoading(false);
	}, [repositoryId]);

	const loadInitial = useCallback(async (targetRepositoryId: string) => {
		const working = await loadWorkingTreeChangesPage(
			targetRepositoryId,
			"Working",
			0,
			null,
		);
		if (!working) throw new Error("Working-tree page was unavailable.");
		const staged = await loadWorkingTreeChangesPage(
			targetRepositoryId,
			"Staged",
			0,
			working.snapshotId,
		);
		if (!staged) throw new Error("Staged working-tree page was unavailable.");
		if (repositoryRef.current !== targetRepositoryId)
			throw new Error("Repository changed while loading working changes.");
		const nextDetails = detailsFromPage(working);
		detailsRef.current = nextDetails;
		setDetails(nextDetails);
		return createPagedWorkingTreeChanges(working, staged);
	}, []);

	const loadPage = useCallback(
		async (group: WorkingTreePageGroup, offset: number) => {
			const current = detailsRef.current;
			const targetRepositoryId = repositoryRef.current;
			if (!current || !targetRepositoryId) return;
			setIsLoading(true);
			try {
				const page = await loadWorkingTreeChangesPage(
					targetRepositoryId,
					group,
					offset,
					current.snapshotId,
				);
				if (!page || repositoryRef.current !== targetRepositoryId) return;
				setState((state) =>
					state.changes
						? {
								status: "loaded",
								changes: mergeWorkingTreePage(state.changes, page),
							}
						: state,
				);
				setDetails((value) => {
					if (!value || value.snapshotId !== page.snapshotId) return value;
					const next = {
						...value,
						stagedOffset: group === "Staged" ? page.offset : value.stagedOffset,
						workingOffset:
							group === "Working" ? page.offset : value.workingOffset,
					};
					detailsRef.current = next;
					return next;
				});
			} catch (error: unknown) {
				setState((state) => ({
					status: "error",
					changes: state.changes,
					message: getWorkingTreeLoadErrorMessage(error),
				}));
			} finally {
				setIsLoading(false);
			}
		},
		[setState],
	);

	const paging: WorkingTreePagingState | null = details
		? { ...details, isLoading, loadPage }
		: null;
	return { loadInitial, paging };
}

function detailsFromPage(
	page: NonNullable<Awaited<ReturnType<typeof loadWorkingTreeChangesPage>>>,
) {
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
