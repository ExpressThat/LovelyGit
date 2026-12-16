import {
	searchResponse,
	searchResult,
} from "@/components/CommitSearch/CommitSearchTestData";
import type { NativeRequestBodies } from "@/lib/nativeMessaging/types";
import { deferred } from "@/test/remoteSync";

export const archiveHash = "a3".repeat(20);

type Search = NativeRequestBodies["SearchCommits"];
let scenario:
	| ((args: Search) => Promise<ReturnType<typeof matchesFor>>)
	| undefined;

function setSearchScenario(search: NonNullable<typeof scenario>) {
	const previous = scenario;
	scenario = search;
	return () => {
		scenario = previous;
	};
}

export function searchHistory(args: Search) {
	return scenario ? scenario(args) : matchesFor(args);
}

function matchesFor({ query, deep, author, scope }: Search) {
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

export function disconnectOnce() {
	let offline = true;
	return setSearchScenario(async (args) => {
		if (offline && args.query === "update") {
			offline = false;
			throw new Error("Cannot read the history on this drive.");
		}
		return matchesFor(args);
	});
}

export function incompleteHistory() {
	return setSearchScenario(async (args) => ({
		...matchesFor(args),
		unreadableTipCount: 1,
	}));
}

export function holdDeepSearch() {
	const gate = deferred<void>();
	const reset = setSearchScenario(async (args) => {
		if (args.deep) await gate.promise;
		return matchesFor(args);
	});
	return () => {
		reset();
		gate.resolve();
	};
}
