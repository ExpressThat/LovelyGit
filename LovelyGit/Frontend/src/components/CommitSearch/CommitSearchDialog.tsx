import { useEffect, useRef, useState } from "react";
import {
	CornerDownLeft,
	LoaderCircle,
	Search,
	Settings,
} from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import {
	Dialog,
	DialogContent,
	DialogDescription,
	DialogHeader,
	DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { useReducedMotion } from "@/lib/motion";
import { AdvancedCommitSearchFilters } from "./AdvancedCommitSearchFilters";
import { CommitSearchContent, CommitSearchStatus } from "./CommitSearchContent";
import {
	emptyCommitSearchFilters,
	hasCommitSearchFilter,
	isKnownCommitSearchScope,
} from "./commitSearchFilters";
import { useCommitSearch } from "./useCommitSearch";
import { useCommitSearchRefs } from "./useCommitSearchRefs";

export function CommitSearchDialog({
	onOpenChange,
	onSelectCommit,
	open,
	repositoryId,
}: {
	onOpenChange: (open: boolean) => void;
	onSelectCommit: (commitHash: string) => void;
	open: boolean;
	repositoryId: string | null;
}) {
	const inputRef = useRef<HTMLInputElement>(null);
	const [query, setQuery] = useState("");
	const [deep, setDeep] = useState(false);
	const [filters, setFilters] = useState(emptyCommitSearchFilters);
	const [filtersOpen, setFiltersOpen] = useState(false);
	const [selectedIndex, setSelectedIndex] = useState(0);
	const searchRefs = useCommitSearchRefs(
		repositoryId,
		open && (filtersOpen || Boolean(filters.scope.trim())),
	);
	const { error, hint, isLoading, isStopped, response, retry, stop } =
		useCommitSearch(
			repositoryId,
			query,
			open,
			deep,
			filters,
			searchRefs.loadFailed ||
				isKnownCommitSearchScope(filters.scope, searchRefs.refs),
		);
	const reduceMotion = useReducedMotion();
	const results = response?.results ?? [];
	const activeIndex = Math.min(selectedIndex, Math.max(results.length - 1, 0));

	useEffect(() => {
		if (!open) {
			setQuery("");
			setSelectedIndex(0);
			setDeep(false);
			setFilters(emptyCommitSearchFilters);
			setFiltersOpen(false);
		}
	}, [open]);
	const changeFilters = (next: typeof filters) => {
		setFilters(next);
		setDeep(false);
		setSelectedIndex(0);
	};
	const selectResult = (index: number) => {
		const result = results[index];
		if (!result) return;
		onOpenChange(false);
		onSelectCommit(result.hash);
	};
	return (
		<Dialog open={open} onOpenChange={onOpenChange}>
			<DialogContent
				initialFocus={inputRef}
				className="flex max-h-[calc(100%-2rem)] flex-col gap-0 overflow-y-auto p-0 sm:max-w-3xl"
			>
				<DialogHeader className="gap-1 border-b px-4 py-3 pr-12">
					<DialogTitle className="flex items-center gap-2">
						<Search aria-hidden="true" className="size-5 text-primary" />
						Search commits
						<kbd className="ml-auto rounded border bg-muted px-1.5 py-0.5 font-mono text-[10px] text-muted-foreground">
							Ctrl F
						</kbd>
					</DialogTitle>
					<DialogDescription>
						Search reachable history by message, author, email, or hash.
					</DialogDescription>
				</DialogHeader>
				<div className="relative p-3">
					<Search
						aria-hidden="true"
						className="absolute left-5 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
					/>
					<Input
						ref={inputRef}
						aria-label="Search commit history"
						className="h-10 pl-9 pr-24 text-sm"
						onChange={(event) => {
							setQuery(event.currentTarget.value);
							setSelectedIndex(0);
							setDeep(false);
						}}
						onInput={(event) => {
							setQuery(event.currentTarget.value);
							setSelectedIndex(0);
							setDeep(false);
						}}
						onKeyDown={(event) => {
							if (event.nativeEvent.isComposing) return;
							if (event.key === "ArrowDown") {
								event.preventDefault();
								setSelectedIndex((index) =>
									results.length === 0
										? 0
										: Math.min(index + 1, results.length - 1),
								);
							} else if (event.key === "ArrowUp") {
								event.preventDefault();
								setSelectedIndex((index) => Math.max(index - 1, 0));
							} else if (event.key === "Enter") {
								event.preventDefault();
								selectResult(activeIndex);
							}
						}}
						placeholder="Try a message, contributor, or 7-character hash"
						value={query}
					/>
					{isLoading ? (
						<LoaderCircle
							aria-label="Searching commits"
							className="absolute right-5 top-1/2 size-4 -translate-y-1/2 motion-safe:animate-spin text-primary"
						/>
					) : null}
					<Button
						aria-expanded={filtersOpen}
						aria-label="Advanced commit filters"
						className="absolute right-12 top-1/2 -translate-y-1/2"
						onClick={() => setFiltersOpen((value) => !value)}
						size="icon-sm"
						variant={hasCommitSearchFilter(filters) ? "secondary" : "ghost"}
					>
						<Settings aria-hidden="true" />
					</Button>
				</div>
				<AdvancedCommitSearchFilters
					filters={filters}
					onChange={changeFilters}
					onClear={() => changeFilters(emptyCommitSearchFilters)}
					open={filtersOpen}
					refs={searchRefs.refs}
					refsLoading={searchRefs.isLoading}
				/>
				<div className="h-[min(58vh,520px)] min-h-32 overflow-y-auto p-2">
					<CommitSearchContent
						error={error}
						hint={hint}
						isLoading={isLoading}
						isStopped={isStopped}
						canSearchDeeper={!deep}
						onRetry={() => {
							inputRef.current?.focus();
							setSelectedIndex(0);
							retry();
						}}
						onStop={() => {
							inputRef.current?.focus();
							stop();
						}}
						onSelect={selectResult}
						onSelectIndex={setSelectedIndex}
						onSearchDeeper={() => {
							inputRef.current?.focus();
							setDeep(true);
							setSelectedIndex(0);
						}}
						query={query}
						reduceMotion={Boolean(reduceMotion)}
						response={response}
						selectedIndex={activeIndex}
					/>
				</div>
				<div className="flex items-center justify-between border-t bg-muted/30 px-4 py-2 text-muted-foreground text-[11px]">
					<CommitSearchStatus
						response={response}
						hasError={Boolean(error)}
						isStopped={isStopped}
						isLoading={isLoading}
						selectedIndex={activeIndex}
					/>
					<span className="flex items-center gap-2">
						↑↓ Navigate
						<span className="flex items-center gap-1">
							<CornerDownLeft aria-hidden="true" className="size-3" /> Open
						</span>
						Esc Close
					</span>
				</div>
			</DialogContent>
		</Dialog>
	);
}
