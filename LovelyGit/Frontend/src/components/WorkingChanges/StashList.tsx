import { useId, useState } from "react";
import {
	Archive,
	ArchiveRestore,
	ChevronDown,
} from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import type { RepositoryStashItem, StashAction } from "@/generated/types";
import { StashVirtualList } from "./StashVirtualList";
import type { StashRecovery } from "./useStashRecovery";

export function StashList({
	applied,
	recovery,
	busyAction,
	isLoading,
	loadError,
	notice,
	onApply,
	onBranch,
	onDrop,
	onInspect,
	onPop,
	stashes,
}: {
	applied?: ReadonlySet<string>;
	recovery?: StashRecovery | null;
	busyAction: StashAction | null;
	isLoading: boolean;
	loadError: string | null;
	notice?: string | null;
	onApply: (stash: RepositoryStashItem) => void;
	onBranch: (stash: RepositoryStashItem) => void;
	onDrop: (stash: RepositoryStashItem) => void;
	onInspect: (stash: RepositoryStashItem) => void;
	onPop: (stash: RepositoryStashItem) => void;
	stashes: RepositoryStashItem[];
}) {
	if (isLoading) return <StashLoading />;
	if (recovery) return <RecoveryNotice recovery={recovery} />;
	if (loadError) {
		return (
			<p
				role="alert"
				className="overflow-auto rounded-md border border-destructive/40 bg-card p-3 text-sm text-foreground [overflow-wrap:anywhere]"
			>
				{loadError}
			</p>
		);
	}
	return (
		<div className="flex min-h-0 flex-col">
			{notice && (
				<p
					role="alert"
					className="mb-2 rounded-md border bg-muted p-2 text-foreground text-sm"
				>
					{notice}
				</p>
			)}
			{stashes.length === 0 ? (
				<StashEmpty />
			) : (
				<StashVirtualList
					applied={applied}
					busyAction={busyAction}
					onApply={onApply}
					onBranch={onBranch}
					onDrop={onDrop}
					onInspect={onInspect}
					onPop={onPop}
					stashes={stashes}
				/>
			)}
		</div>
	);
}

function StashLoading() {
	return (
		<div aria-label="Loading stashes" className="grid gap-2" role="status">
			<div className="h-24 motion-safe:animate-pulse rounded-lg bg-muted" />
			<div className="h-24 motion-safe:animate-pulse rounded-lg bg-muted" />
		</div>
	);
}

function StashEmpty() {
	return (
		<div className="grid place-items-center rounded-lg border border-dashed px-4 py-8 text-center">
			<Archive
				aria-hidden="true"
				className="mb-2 size-6 text-muted-foreground"
			/>
			<p className="font-medium">No saved stashes</p>
			<p className="mt-1 max-w-64 text-xs text-muted-foreground">
				Create one above when you need to change context without committing.
			</p>
		</div>
	);
}

function RecoveryNotice({ recovery }: { recovery: StashRecovery }) {
	const [expanded, setExpanded] = useState(false);
	const detailsId = useId();
	return (
		<div className="max-h-full self-start motion-safe:animate-in motion-safe:fade-in overflow-auto rounded-lg border bg-card p-3 text-sm [overflow-wrap:anywhere]">
			<div role="alert">
				<div className="flex items-center gap-2 font-medium">
					<ArchiveRestore aria-hidden="true" className="size-4 text-primary" />
					Work restored
				</div>
				<p className="mt-2">
					Stash <code>{recovery.hash.slice(0, 7)}</code> was already applied
					{recovery.branch ? (
						<>
							{" "}
							to <bdi>{recovery.branch}</bdi>
						</>
					) : null}
					. Git couldn’t confirm its removal.
				</p>
				<p className="mt-1">
					Check your changes, then reload saved stashes. If the entry remains,
					inspect it before deleting it.
				</p>
			</div>
			<Button
				aria-controls={detailsId}
				aria-expanded={expanded}
				className="mt-2 -ml-2 gap-1 text-xs"
				onClick={() => setExpanded(!expanded)}
				size="sm"
				type="button"
				variant="ghost"
			>
				<ChevronDown
					aria-hidden="true"
					className={expanded ? "size-3 rotate-180" : "size-3"}
				/>
				Git details
			</Button>
			<p
				id={detailsId}
				hidden={!expanded}
				className="mt-1 text-xs text-muted-foreground"
			>
				{recovery.warning}
			</p>
		</div>
	);
}
