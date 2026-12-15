import { useEffect, useState } from "react";
import type { RepositoryRefItem } from "@/generated/types";
import {
	getCachedRepositoryRefs,
	loadRepositoryRefs,
} from "@/lib/repositoryRefsCache";

export function useCommitSearchRefs(
	repositoryId: string | null,
	enabled: boolean,
) {
	const id = enabled ? repositoryId : null;
	const [loaded, setLoaded] = useState<{
		id: string;
		refs: RepositoryRefItem[];
		loadFailed: boolean;
	} | null>(null);

	useEffect(() => {
		if (!id) {
			setLoaded(null);
			return;
		}
		const cached = getCachedRepositoryRefs(id);
		if (cached) {
			setLoaded({ id, refs: cached.refs, loadFailed: false });
			return;
		}

		let active = true;
		setLoaded(null);
		void loadRepositoryRefs(id)
			.then(({ refs }) => {
				if (active) setLoaded({ id, refs, loadFailed: false });
			})
			.catch(() => {
				if (active) setLoaded({ id, refs: [], loadFailed: true });
			});
		return () => {
			active = false;
		};
	}, [id]);

	const current = loaded?.id === id ? loaded : null;
	return {
		isLoading: Boolean(id && !current),
		loadFailed: current?.loadFailed ?? false,
		refs: current?.refs ?? [],
	};
}
