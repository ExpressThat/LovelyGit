import { shortHash } from "@/components/CommitGraph/utils/format";
import { AlertTriangle, Search } from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import type { CommitSearchResponse } from "@/generated/types";
import { motion } from "@/lib/motion";
import { CommitSearchResultList } from "./CommitSearchResultList";

export type CommitSearchContentProps = {
	canSearchDeeper: boolean;
	error: string | null;
	hint: string | null;
	isLoading: boolean;
	isStopped: boolean;
	onRetry: () => void;
	onStop: () => void;
	onSearchDeeper: () => void;
	onSelect: (index: number) => void;
	onSelectIndex: (index: number) => void;
	query: string;
	reduceMotion: boolean;
	response: CommitSearchResponse | null;
	selectedIndex: number;
};

export function CommitSearchContent(props: CommitSearchContentProps) {
	if (props.error || props.isStopped) {
		return (
			<div className="flex flex-wrap items-center justify-between gap-3 rounded-lg border bg-card p-3">
				{props.error ? (
					<p
						role="alert"
						className="flex min-w-0 items-center gap-2 wrap-anywhere text-sm"
					>
						<AlertTriangle
							aria-hidden="true"
							className="size-4 shrink-0 text-destructive"
						/>
						{props.error}
					</p>
				) : (
					<p className="text-sm">Search stopped.</p>
				)}
				<Button onClick={props.onRetry} size="sm" variant="secondary">
					Retry search
				</Button>
			</div>
		);
	}
	if (!props.response) {
		if (!props.isLoading) return <SearchPrompt {...props} />;
		return (
			<div className="flex h-full min-h-0 flex-col gap-2">
				{!props.canSearchDeeper && (
					<div className="flex items-center justify-between gap-2 rounded-lg border bg-card px-3 py-2 text-sm">
						Searching older commits…
						<Button onClick={props.onStop} size="sm" variant="secondary">
							Stop search
						</Button>
					</div>
				)}
				<SearchSkeleton />
			</div>
		);
	}
	const incomplete = props.response.unreadableTipCount > 0;
	return (
		<div className="flex h-full min-h-0 flex-col gap-1">
			{incomplete && (
				<div className="flex flex-wrap items-center justify-between gap-2 rounded-lg border bg-card px-3 py-2 text-sm">
					<p role="alert" className="flex items-center gap-2">
						<AlertTriangle aria-hidden="true" className="size-4 shrink-0" />
						Some history is unavailable. Results may be incomplete.
					</p>
					<Button onClick={props.onRetry} size="sm" variant="secondary">
						Retry search
					</Button>
				</div>
			)}
			{props.response.isPartial ? (
				<SearchLimitNotice {...props} response={props.response} />
			) : null}
			{props.response.results.length === 0 ? (
				!props.response.isPartial && (
					<p className="py-16 text-center text-muted-foreground">
						{incomplete
							? "No matches in the available history."
							: props.query.trim()
								? `No commits match “${props.query.trim()}”.`
								: "No commits match these filters."}
					</p>
				)
			) : (
				<motion.div
					animate={{ opacity: 1, y: 0 }}
					className="flex min-h-0 flex-1 flex-col"
					initial={{ opacity: 0, y: props.reduceMotion ? 0 : 4 }}
				>
					<CommitSearchResultList
						onSelect={props.onSelect}
						onSelectIndex={props.onSelectIndex}
						query={props.query}
						results={props.response.results}
						selectedIndex={props.selectedIndex}
					/>
				</motion.div>
			)}
		</div>
	);
}

function SearchPrompt({ hint }: CommitSearchContentProps) {
	return (
		<div className="grid place-items-center gap-2 py-16 text-center text-muted-foreground">
			<Search aria-hidden="true" className="size-8 text-primary/60" />
			<p aria-live="polite">{hint ?? "Find any reachable commit."}</p>
			<p className="text-xs">
				Results stay local and use LovelyGit's native parser.
			</p>
		</div>
	);
}

function SearchLimitNotice({
	canSearchDeeper,
	onSearchDeeper,
	response,
}: CommitSearchContentProps & { response: CommitSearchResponse }) {
	return (
		<div className="flex items-center justify-between gap-3 rounded-lg border bg-card px-3 py-2 text-muted-foreground text-xs">
			<span>
				{canSearchDeeper
					? `Searched the first ${response.scannedCommitCount.toLocaleString()} commits to stay responsive.`
					: `Deep search reached its ${response.scannedCommitCount.toLocaleString()}-commit safety limit.`}
			</span>
			{canSearchDeeper ? (
				<Button onClick={onSearchDeeper} size="xs" variant="secondary">
					<Search aria-hidden="true" /> Search deeper
				</Button>
			) : null}
		</div>
	);
}

function SearchSkeleton() {
	return (
		<div
			aria-label="Searching commit history"
			className="grid min-h-0 flex-1 auto-rows-fr gap-1 overflow-hidden"
			role="status"
		>
			{[1, 2, 3, 4, 5].map((key) => (
				<div
					className="max-h-[68px] motion-safe:animate-pulse rounded-lg bg-card"
					key={key}
				/>
			))}
		</div>
	);
}

export function CommitSearchStatus({
	response,
	hasError,
	isStopped,
	isLoading,
	selectedIndex,
}: {
	response: CommitSearchResponse | null;
	hasError: boolean;
	isStopped: boolean;
	isLoading: boolean;
	selectedIndex: number;
}) {
	const selected = response?.results[selectedIndex];
	return (
		<span aria-live="polite" aria-atomic="true">
			{response ? (
				<>
					{response.results.length} of {response.matchingCommitCount} matches ·{" "}
					{response.scannedCommitCount.toLocaleString()} commits
					{response.isPartial ? " (bounded)" : ""}
					{selected ? (
						<span className="sr-only">
							{" "}
							Selected {selectedIndex + 1} of {response.results.length},{" "}
							{shortHash(selected.hash)}, {selected.subject}
						</span>
					) : null}
				</>
			) : isLoading ? (
				"Searching…"
			) : isStopped ? (
				"Stopped"
			) : hasError ? (
				"Search failed"
			) : (
				"Ready"
			)}
		</span>
	);
}
