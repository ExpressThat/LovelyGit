import {
	searchResponse,
	searchResult,
} from "@/components/CommitSearch/CommitSearchTestData";
import type { NativeRequestBodies } from "@/lib/nativeMessaging/types";

export const archiveHash = "a3".repeat(20);

export function searchHistory({
	query,
	deep,
	author,
	scope,
}: NativeRequestBodies["SearchCommits"]) {
	if (query === "offline")
		throw new Error("Cannot read the history on this drive.");
	if (scope && scope !== "main") return searchResponse([]);
	const subjects = [
		"Update search labels",
		"Update archive index",
		"Update help page",
	];
	const matches = subjects
		.map((subject, index) =>
			searchResult({
				subject,
				preview: subject,
				hash: index === 1 ? archiveHash : String(index + 1).repeat(40),
				refs: index === 0 ? ["main"] : [],
			}),
		)
		.filter(
			(row) =>
				row.subject.toLowerCase().includes(query.toLowerCase()) &&
				row.author.toLowerCase().includes(author.toLowerCase()),
		);
	const partial = !deep && matches.length > 2;
	return {
		...searchResponse(partial ? matches.slice(0, 2) : matches),
		scope,
		query,
		author,
		isPartial: partial,
		scannedCommitCount: partial ? 8000 : 8080,
	};
}
