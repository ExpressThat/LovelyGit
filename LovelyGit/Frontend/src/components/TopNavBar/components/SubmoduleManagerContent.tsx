import { useEffect, useLayoutEffect, useRef, useState } from "react";
import {
	Boxes,
	LoaderCircle,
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
import type { GitSubmodule } from "@/generated/types";
import { DeinitializeSubmoduleDialog } from "./DeinitializeSubmoduleDialog";
import { SubmoduleVirtualList } from "./SubmoduleVirtualList";
import { useSubmoduleManager } from "./useSubmoduleManager";

export function SubmoduleManagerContent({
	repositoryId,
	onBusyChange,
}: {
	repositoryId: string;
	onBusyChange?: (busy: boolean) => void;
}) {
	const manager = useSubmoduleManager(repositoryId);
	const [target, setTarget] = useState<GitSubmodule | null>(null);
	const [query, setQuery] = useState("");
	const filter = useRef<HTMLInputElement>(null);
	const { load, submodules, busyPath, isLoading, error, failure } = manager;
	const busy = busyPath !== null;
	useLayoutEffect(() => {
		onBusyChange?.(busy);
		return () => onBusyChange?.(false);
	}, [busy, onBusyChange]);
	useEffect(() => {
		void load();
	}, [load]);

	const term = query.trim().toLowerCase();
	const matches = term
		? submodules.filter(
				(row) =>
					row.name.toLowerCase().includes(term) ||
					row.path.toLowerCase().includes(term) ||
					row.currentCommit?.toLowerCase().includes(term) ||
					row.expectedCommit?.toLowerCase().includes(term),
			)
		: submodules;
	const count = term
		? `${matches.length} of ${submodules.length}`
		: `${submodules.length} configured`;

	function closeReview() {
		manager.clearFailure();
		setTarget(null);
	}

	async function confirm() {
		if (!target || busy) return;
		const close = await manager.run(
			target.path,
			"Deinitialize",
			target.reviewId,
		);
		if (close) closeReview();
	}

	return (
		<>
			<DialogContent
				className="flex max-h-[86dvh] min-w-0 flex-col gap-3 overflow-y-auto motion-reduce:animate-none sm:max-w-2xl"
				showCloseButton={!busy}
			>
				<DialogHeader>
					<DialogTitle className="flex items-center gap-2">
						<Boxes aria-hidden="true" className="size-5 text-primary" />
						Submodules
					</DialogTitle>
					<DialogDescription>
						Manage nested repositories and compare their checked-out commits
						with HEAD.
					</DialogDescription>
				</DialogHeader>
				<div className="flex items-center gap-2">
					<div className="relative min-w-0 flex-1">
						<Search
							aria-hidden="true"
							className="absolute left-2 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
						/>
						<Input
							ref={filter}
							aria-label="Filter submodules"
							placeholder="Filter by name, path or commit"
							type="search"
							className="pl-8"
							disabled={busy}
							value={query}
							onChange={(event) => setQuery(event.currentTarget.value)}
							onInput={(event) => setQuery(event.currentTarget.value)}
						/>
					</div>
					<Button
						disabled={isLoading || busy}
						onClick={() => void load()}
						size="sm"
						variant="outline"
					>
						<RefreshCw
							aria-hidden="true"
							className={isLoading ? "motion-safe:animate-spin" : ""}
						/>
						Refresh
					</Button>
				</div>
				{!target && (error || failure) && (
					<p
						role="alert"
						className="rounded-md border bg-card p-3 text-sm [overflow-wrap:anywhere]"
					>
						{error || failure}
					</p>
				)}
				{!error && (
					<p
						role="status"
						className="flex items-center gap-2 text-xs text-muted-foreground [overflow-wrap:anywhere]"
					>
						{isLoading || busy ? (
							<LoaderCircle
								aria-hidden="true"
								className="size-4 motion-safe:animate-spin"
							/>
						) : null}
						{isLoading
							? "Reading submodules…"
							: busy
								? `Working on ${busyPath}…`
								: count}
					</p>
				)}
				{!isLoading &&
					!error &&
					(matches.length > 0 ? (
						<div className="min-h-24 shrink-0">
							<SubmoduleVirtualList
								key={term}
								busyPath={busyPath}
								busyAction={manager.busyAction}
								onDeinitialize={(path) => {
									const selected = matches.find((row) => row.path === path);
									if (
										!busy &&
										selected?.reviewId &&
										selected.state === "Current"
									) {
										manager.clearFailure();
										setTarget(selected);
									}
								}}
								onRun={(path, action) => void manager.run(path, action)}
								submodules={matches}
							/>
						</div>
					) : (
						<div className="grid justify-items-center gap-3 py-6 text-sm">
							{!submodules.length ? (
								<p>No submodules are configured.</p>
							) : (
								<>
									<p>No matching submodules.</p>
									<Button
										variant="outline"
										size="sm"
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
					))}
			</DialogContent>
			{target && (
				<DeinitializeSubmoduleDialog
					submodule={target}
					busy={busy}
					error={failure}
					onCancel={closeReview}
					onConfirm={() => void confirm()}
				/>
			)}
		</>
	);
}
