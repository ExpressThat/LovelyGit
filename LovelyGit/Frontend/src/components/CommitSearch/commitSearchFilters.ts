export type CommitSearchFilters = {
	author: string;
	afterDate: string;
	beforeDate: string;
	scope: string;
};

export const emptyCommitSearchFilters: CommitSearchFilters = {
	author: "",
	afterDate: "",
	beforeDate: "",
	scope: "",
};

export function toSearchBoundaries(filters: CommitSearchFilters) {
	return {
		afterUnixSeconds: dateStart(filters.afterDate),
		beforeUnixSeconds: filters.beforeDate
			? dateStart(filters.beforeDate, 1)
			: null,
	};
}

export function hasCommitSearchFilter(filters: CommitSearchFilters) {
	return Boolean(
		filters.author.trim() ||
			filters.scope.trim() ||
			filters.afterDate ||
			filters.beforeDate,
	);
}

export function isCommitSearchDateRangeValid(
	filters: CommitSearchFilters,
	{ afterUnixSeconds, beforeUnixSeconds } = toSearchBoundaries(filters),
) {
	if (filters.afterDate && afterUnixSeconds === null) return false;
	if (filters.beforeDate && beforeUnixSeconds === null) return false;
	return (
		afterUnixSeconds === null ||
		beforeUnixSeconds === null ||
		afterUnixSeconds < beforeUnixSeconds
	);
}

export function isKnownCommitSearchScope(
	scope: string,
	refs: RepositoryRefItem[],
) {
	const normalized = scope.trim();
	if (!normalized || normalized.toUpperCase() === "HEAD") return true;
	return refs.some((reference) => {
		if (reference.name === normalized) return true;
		const prefix =
			reference.kind === "Local"
				? "refs/heads/"
				: reference.kind === "Remote"
					? "refs/remotes/"
					: reference.kind === "Tag"
						? "refs/tags/"
						: "";
		return prefix.length > 0 && `${prefix}${reference.name}` === normalized;
	});
}

function dateStart(value: string, addDays = 0) {
	if (!/^\d{4,}-\d{2}-\d{2}$/.test(value)) return null;
	const [year, month, day] = value.split("-").map(Number);
	if (year < 1970) return null;
	const date = new Date(Date.UTC(year, month - 1, day));
	if (
		date.getUTCFullYear() !== year ||
		date.getUTCMonth() !== month - 1 ||
		date.getUTCDate() !== day
	)
		return null;
	return date.getTime() / 1000 + 86400 * addDays;
}

import type { RepositoryRefItem } from "@/generated/types";
