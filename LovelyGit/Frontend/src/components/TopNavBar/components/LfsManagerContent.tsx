import { useEffect, useLayoutEffect, useRef, useState } from "react";
import {
	HardDriveDownload,
	LoaderCircle,
	Plus,
	RefreshCw,
	Search,
} from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import {
	DialogContent,
	DialogDescription,
	DialogHeader,
	DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import type { GitLfsAction } from "@/generated/types";
import { LfsActions } from "./LfsActions";
import { LfsPatternVirtualList } from "./LfsPatternVirtualList";
import { PruneLfsDialog } from "./PruneLfsDialog";
import { useLfsManager } from "./useLfsManager";

const progress: Record<GitLfsAction, string> = {
	Install: "Installing local hooks…",
	Fetch: "Fetching LFS objects…",
	Pull: "Updating LFS objects…",
	Track: "Tracking pattern…",
	Untrack: "Removing pattern…",
	Prune: "Pruning local cache…",
};

export function LfsManagerContent({
	repositoryId,
	onBusyChange,
}: {
	repositoryId: string;
	onBusyChange?: (busy: boolean) => void;
}) {
	const manager = useLfsManager(repositoryId);
	const { state, isLoading, busyAction, load, error, failure, run } = manager;
	const [pattern, setPattern] = useState("");
	const [query, setQuery] = useState("");
	const [confirmPrune, setConfirmPrune] = useState(false);
	const refresh = useRef<HTMLButtonElement>(null);
	const filter = useRef<HTMLInputElement>(null);
	const busy = busyAction !== null;
	const disabled = busy || !state?.isAvailable;
	useLayoutEffect(() => {
		onBusyChange?.(busy);
		return () => onBusyChange?.(false);
	}, [busy, onBusyChange]);
	useEffect(() => {
		void load();
	}, [load]);
	useEffect(() => {
		if (error) {
			setConfirmPrune(false);
			refresh.current?.focus();
		}
	}, [error]);

	const patterns = state?.trackedPatterns ?? [];
	const term = query.trim().toLowerCase();
	const matches = term
		? patterns.filter((item) => item.toLowerCase().includes(term))
		: patterns;
	const count =
		patterns.length === 10_000 ? "first 10,000" : String(patterns.length);
	const label = term ? `${matches.length} of ${count}` : `${count} shown`;

	function closeReview() {
		setConfirmPrune(false);
		manager.clearFailure();
	}

	return (
		<>
			<DialogContent
				showCloseButton={!busy}
				className="flex max-h-[88dvh] min-w-0 flex-col gap-3 overflow-y-auto motion-reduce:animate-none sm:max-w-2xl"
			>
				<DialogHeader>
					<DialogTitle className="flex items-center gap-2">
						<HardDriveDownload
							aria-hidden="true"
							className="size-5 text-primary"
						/>{" "}
						Git LFS
					</DialogTitle>
					<DialogDescription>
						Track large files and manage this repository’s local object cache.
					</DialogDescription>
				</DialogHeader>
				<div className="flex items-center justify-between gap-2">
					<p
						role="status"
						className="flex items-center gap-2 text-muted-foreground text-xs"
					>
						{(busy || isLoading) && (
							<LoaderCircle
								aria-hidden="true"
								className="size-4 shrink-0 motion-safe:animate-spin"
							/>
						)}
						{isLoading
							? "Reading Git LFS state…"
							: busyAction
								? progress[busyAction]
								: state
									? `Tracked patterns · ${label}`
									: ""}
					</p>
					<Button
						ref={refresh}
						size="sm"
						variant="outline"
						disabled={busy || isLoading}
						onClick={() => void load()}
					>
						<RefreshCw aria-hidden="true" />
						Refresh
					</Button>
				</div>
				{(error || (!confirmPrune && failure)) && (
					<p
						role="alert"
						className="rounded-md border bg-card p-3 text-sm [overflow-wrap:anywhere]"
					>
						{error || failure}
					</p>
				)}
				{state && !isLoading && (
					<>
						<LfsActions
							available={state.isAvailable}
							initialized={state.isInitialized}
							busy={busy}
							onAction={(action) => {
								if (action === "Prune") {
									manager.clearFailure();
									setConfirmPrune(true);
								} else void run(action);
							}}
						/>
						<form
							className="flex flex-wrap gap-2"
							onSubmit={async (event) => {
								event.preventDefault();
								if (
									!disabled &&
									pattern.trim() &&
									(await run("Track", pattern.trim()))
								) {
									setPattern("");
									setQuery("");
								}
							}}
						>
							<Input
								aria-label="LFS path pattern"
								className="min-w-32 flex-1"
								disabled={disabled}
								maxLength={4096}
								onChange={(event) => setPattern(event.target.value)}
								onInput={(event) => setPattern(event.currentTarget.value)}
								placeholder="e.g. *.psd or Assets/**"
								value={pattern}
							/>
							<Button disabled={disabled || !pattern.trim()} type="submit">
								<Plus aria-hidden="true" />
								Track pattern
							</Button>
						</form>
						{patterns.length > 0 && (
							<div className="relative">
								<Search
									aria-hidden="true"
									className="absolute top-1/2 left-2 size-4 -translate-y-1/2 text-muted-foreground"
								/>
								<Input
									ref={filter}
									type="search"
									className="pl-8"
									aria-label="Filter tracked patterns"
									placeholder="Filter tracked patterns"
									value={query}
									disabled={busy}
									onChange={(event) => setQuery(event.currentTarget.value)}
									onInput={(event) => setQuery(event.currentTarget.value)}
								/>
							</div>
						)}
						{matches.length > 0 ? (
							<div className="h-[min(32dvh,17rem)] min-h-24 shrink-0">
								<LfsPatternVirtualList
									key={term}
									busyPattern={
										busyAction === "Untrack" ? manager.busyPattern : null
									}
									disabled={disabled}
									onRemove={(item) => void run("Untrack", item)}
									patterns={matches}
								/>
							</div>
						) : (
							<div className="py-4 text-center text-muted-foreground text-sm">
								{patterns.length === 0 ? (
									"No path patterns are tracked by Git LFS yet."
								) : (
									<>
										<p>No matching patterns.</p>
										<Button
											size="sm"
											variant="link"
											onClick={() => {
												setQuery("");
												filter.current?.focus();
											}}
										>
											Clear filter
										</Button>
									</>
								)}
							</div>
						)}
					</>
				)}
			</DialogContent>
			{confirmPrune && state && (
				<PruneLfsDialog
					busy={busy}
					failure={failure}
					onCancel={closeReview}
					onConfirm={async () => {
						if (!disabled && (await run("Prune"))) closeReview();
					}}
				/>
			)}
		</>
	);
}
