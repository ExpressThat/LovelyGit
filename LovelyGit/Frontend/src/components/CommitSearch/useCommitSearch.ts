import { useEffect, useMemo, useState } from "react";
import type { CommitSearchResponse } from "@/generated/types";
import {
	sendRequestWithoutResponse,
	sendRequestWithResponse,
} from "@/lib/commands";
import {
	type CommitSearchFilters,
	emptyCommitSearchFilters,
	hasCommitSearchFilter,
	isCommitSearchDateRangeValid,
	toSearchBoundaries,
} from "./commitSearchFilters";

const SEARCH_DEBOUNCE_MS = 140;
const MINIMUM_QUERY_LENGTH = 2;

export function useCommitSearch(
	repositoryId: string | null,
	query: string,
	enabled: boolean,
	deep = false,
	filters: CommitSearchFilters = emptyCommitSearchFilters,
	scopeIsValid = true,
) {
	const normalizedQuery = query.trim();
	const normalizedAuthor = filters.author.trim();
	const normalizedScope = filters.scope.trim();
	const { afterUnixSeconds, beforeUnixSeconds } = toSearchBoundaries(filters);
	const canSearch =
		(normalizedQuery.length >= MINIMUM_QUERY_LENGTH ||
			hasCommitSearchFilter(filters)) &&
		(normalizedAuthor.length === 0 ||
			normalizedAuthor.length >= MINIMUM_QUERY_LENGTH) &&
		isCommitSearchDateRangeValid(filters);
	const requestIsValid = enabled && canSearch && scopeIsValid;
	// The same identity drives the debounce and gates selection during render.
	const request = useMemo(() => {
		if (!requestIsValid || !repositoryId) return null;
		return {
			afterUnixSeconds,
			author: normalizedAuthor,
			beforeUnixSeconds,
			deep,
			knownRepositoryId: repositoryId,
			limit: deep ? 100 : 50,
			query: normalizedQuery,
			scope: normalizedScope,
		};
	}, [
		afterUnixSeconds,
		beforeUnixSeconds,
		requestIsValid,
		deep,
		normalizedAuthor,
		normalizedQuery,
		normalizedScope,
		repositoryId,
	]);
	const [completed, setCompleted] = useState<{
		request: NonNullable<typeof request>;
		response: CommitSearchResponse | null;
		error: string | null;
	} | null>(null);

	useEffect(() => {
		if (!enabled || !repositoryId) return;
		return () => {
			sendRequestWithoutResponse({
				arguments: { knownRepositoryId: repositoryId },
				commandType: "CancelCommitSearch",
			});
		};
	}, [enabled, repositoryId]);

	useEffect(() => {
		setCompleted(null);
		if (!request) return;
		let active = true;
		const timer = window.setTimeout(() => {
			void sendRequestWithResponse(
				{ arguments: request, commandType: "SearchCommits" },
				request.deep ? { timeoutMs: 12_000 } : undefined,
			)
				.then((response) => {
					if (active) setCompleted({ request, response, error: null });
				})
				.catch((reason) => {
					if (!active) return;
					const error =
						reason instanceof Error ? reason.message : "Commit search failed.";
					setCompleted({ request, response: null, error });
				});
		}, SEARCH_DEBOUNCE_MS);

		return () => {
			active = false;
			window.clearTimeout(timer);
		};
	}, [request]);

	const current = completed?.request === request ? completed : null;
	return {
		error: current?.error ?? null,
		isLoading: Boolean(request && !current),
		minimumQueryLength: MINIMUM_QUERY_LENGTH,
		response: current?.response ?? null,
	};
}
