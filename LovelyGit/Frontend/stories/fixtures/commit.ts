import type {
	CommitDetailsResponse,
	RepositoryRefItem,
	RepositoryRefsResponse,
} from "@/generated/types";

export const commit: CommitDetailsResponse = {
	hash: "c7a33f5a263883c4332289789bcbc104a212ab25",
	parents: ["0".repeat(40), "1".repeat(40)],
	author: "Jo Ellis",
	email: "jo@example.test",
	date: 1704067200,
	subject: "Restore keyboard navigation",
	body: "Keep the current file focused after paging.",
	message:
		"Restore keyboard navigation\n\nKeep the current file focused after paging.",
	stats: { additions: 12, deletions: 3 },
	hasLineStats: true,
	hasUnavailableObjects: false,
	signatureKind: "Ssh",
	changedFiles: [
		{
			path: "src/Focus.tsx",
			oldPath: null,
			status: "Modified",
			additions: 12,
			deletions: 3,
			isBinary: false,
		},
		{
			path: "docs/日本語.md",
			oldPath: "docs/guide.md",
			status: "Renamed",
			additions: 0,
			deletions: 0,
			isBinary: false,
		},
	],
};

export const refs: RepositoryRefItem[] = Array.from(
	{ length: 32 },
	(_, index) => ({
		commitHash: commit.hash,
		kind: index === 0 ? "Local" : "Tag",
		name: index === 0 ? "main" : `release-${index}`,
		remoteUrl: null,
	}),
);

export const repositoryRefs: RepositoryRefsResponse = {
	refs,
	currentBranchName: "main",
	remotePrefixes: [],
	compactRefsGzipBase64: null,
	tagLimit: 100,
	isTagLimitReached: false,
	worktrees: [],
	stashes: [],
	branchUpstreams: [],
};
