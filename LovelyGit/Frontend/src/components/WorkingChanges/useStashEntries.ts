import {
	useCallback,
	useEffect,
	useLayoutEffect,
	useRef,
	useState,
} from "react";
import { CommitRefKind, type RepositoryStashItem } from "@/generated/types";
import { loadRepositoryRefs } from "@/lib/repositoryRefsCache";

export function useStashEntries(repositoryId: string, open: boolean) {
	const [stashes, setStashes] = useState<RepositoryStashItem[]>([]);
	const [branchNames, setBranchNames] = useState<string[]>([]);
	const [isLoading, setIsLoading] = useState(false);
	const [loadError, setLoadError] = useState<string | null>(null);
	const loadRequestId = useRef(0);

	const replace = useCallback(
		(entries: RepositoryStashItem[], problem: string | null = null) => {
			loadRequestId.current++;
			setIsLoading(false);
			setLoadError(problem);
			setStashes(entries);
		},
		[],
	);
	const active = useRef(repositoryId);
	useLayoutEffect(() => {
		if (active.current !== repositoryId) {
			active.current = repositoryId;
			replace([]);
			setBranchNames([]);
		}
		return () => {
			loadRequestId.current++;
		};
	}, [repositoryId, replace]);
	const loadStashes = useCallback(
		async (forceRefresh = false) => {
			const requestId = ++loadRequestId.current;
			setIsLoading(true);
			setLoadError(null);
			try {
				const response = await loadRepositoryRefs(repositoryId, forceRefresh);
				if (requestId !== loadRequestId.current) return null;
				setStashes(response.stashes);
				setBranchNames(
					(response.refs ?? [])
						.filter((item) => item.kind === CommitRefKind.Local)
						.map((item) => item.name),
				);
				return response.stashes;
			} catch (error) {
				if (requestId !== loadRequestId.current) return null;
				setStashes([]);
				setLoadError(
					error instanceof Error ? error.message : "Failed to load stashes.",
				);
			} finally {
				if (requestId === loadRequestId.current) setIsLoading(false);
			}
			return null;
		},
		[repositoryId],
	);

	useEffect(() => {
		if (open) void loadStashes();
	}, [open, loadStashes]);

	return { branchNames, isLoading, loadError, loadStashes, replace, stashes };
}
