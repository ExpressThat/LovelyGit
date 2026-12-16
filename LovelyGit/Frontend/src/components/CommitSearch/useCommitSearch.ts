import { useEffect, useMemo, useRef, useState } from "react";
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

function cancelSearch(knownRepositoryId: string) {
	sendRequestWithoutResponse({
		arguments: { knownRepositoryId },
		commandType: "CancelCommitSearch",
	});
}

function validationMessage(
	query: string,
	filters: CommitSearchFilters,
	scopeIsValid: boolean,
	bounds: ReturnType<typeof toSearchBoundaries>,
) {
	if (query && query.length < MINIMUM_QUERY_LENGTH)
		return `Enter at least ${MINIMUM_QUERY_LENGTH} characters.`;
	const author = filters.author.trim();
	if (author && author.length < MINIMUM_QUERY_LENGTH)
		return `Enter at least ${MINIMUM_QUERY_LENGTH} characters for the author.`;
	if (!isCommitSearchDateRangeValid(filters, bounds)) {
		if (
			(filters.afterDate && bounds.afterUnixSeconds === null) ||
			(filters.beforeDate && bounds.beforeUnixSeconds === null)
		) {
			return "Choose a valid date on or after January 1, 1970.";
		}
		return "Choose an end date on or after the start date.";
	}
	if (!scopeIsValid)
		return "Choose a branch or tag, or clear the branch filter.";
	return null;
}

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
	const bounds = toSearchBoundaries(filters);
	const { afterUnixSeconds, beforeUnixSeconds } = bounds;
	const hint = validationMessage(
		normalizedQuery,
		filters,
		scopeIsValid,
		bounds,
	);
	const valid =
		enabled &&
		!hint &&
		Boolean(normalizedQuery || hasCommitSearchFilter(filters));

	// Depth changes can reuse a completed partial scan with the same criteria.
	const criteria = useMemo(() => {
		if (!valid || !repositoryId) return null;
		return {
			afterUnixSeconds,
			author: normalizedAuthor,
			beforeUnixSeconds,
			knownRepositoryId: repositoryId,
			query: normalizedQuery,
			scope: normalizedScope,
		};
	}, [
		afterUnixSeconds,
		beforeUnixSeconds,
		valid,
		normalizedAuthor,
		normalizedQuery,
		normalizedScope,
		repositoryId,
	]);
	const [attempt, setAttempt] = useState(0);
	const request = useMemo(
		() => criteria && { criteria, deep, attempt },
		[criteria, deep, attempt],
	);
	const [stopped, setStopped] = useState<typeof request>(null);
	const isStopped = Boolean(request && stopped === request);
	const activeRequest = isStopped ? null : request;
	const [completed, setCompleted] = useState<{
		request: NonNullable<typeof request>;
		response: CommitSearchResponse | null;
		error: string | null;
	} | null>(null);
	const native = useRef<{
		criteria: NonNullable<typeof criteria>;
		partial: boolean;
	} | null>(null);

	useEffect(() => {
		if (!enabled || !repositoryId) return;
		return () => {
			native.current = null;
			cancelSearch(repositoryId);
		};
	}, [enabled, repositoryId]);

	useEffect(() => {
		const previous = native.current;
		if (
			previous &&
			!(
				previous.partial &&
				activeRequest?.deep &&
				previous.criteria === activeRequest.criteria
			)
		) {
			native.current = null;
			cancelSearch(previous.criteria.knownRepositoryId);
		}
		setCompleted(null);
		if (!activeRequest) return;
		let active = true;
		const timer = window.setTimeout(() => {
			const { criteria, deep } = activeRequest;
			native.current = { criteria, partial: false };
			void sendRequestWithResponse(
				{
					arguments: { ...criteria, deep, limit: deep ? 100 : 50 },
					commandType: "SearchCommits",
				},
				deep ? { timeoutMs: 12_000 } : undefined,
			)
				.then((response) => {
					if (!active) return;
					native.current =
						response.isPartial && !response.unreadableTipCount
							? { criteria, partial: true }
							: null;
					setCompleted({ request: activeRequest, response, error: null });
				})
				.catch((reason) => {
					if (!active) return;
					// The transport can time out while the native reader is still running.
					native.current = null;
					cancelSearch(criteria.knownRepositoryId);
					const error =
						reason instanceof Error && reason.message
							? reason.message
							: "Commit search failed.";
					setCompleted({ request: activeRequest, response: null, error });
				});
		}, SEARCH_DEBOUNCE_MS);
		return () => {
			active = false;
			window.clearTimeout(timer);
		};
	}, [activeRequest]);

	const current = completed?.request === activeRequest ? completed : null;
	return {
		error: current?.error ?? null,
		hint,
		isLoading: Boolean(activeRequest && !current),
		isStopped,
		minimumQueryLength: MINIMUM_QUERY_LENGTH,
		response: current?.response ?? null,
		retry: () => setAttempt((value) => value + 1),
		stop: () => setStopped(request),
	};
}
