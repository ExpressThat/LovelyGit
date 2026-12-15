import { type RefObject, useState } from "react";
import { DeferredPrimaryOverlay } from "@/AppPrimaryOverlays";
import { Archive, FileSearch } from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import {
	Dialog,
	DialogContent,
	DialogDescription,
	DialogHeader,
	DialogTitle,
} from "@/components/ui/dialog";
import type { RepositoryStashItem } from "@/generated/types";
import { createDeferredLoader } from "@/lib/deferredLoader";
import { AnimatePresence, motion, useReducedMotion } from "@/lib/motion";
import { StashInspectionFileList } from "./StashInspectionFileList";
import {
	type StashInspectionFile,
	useStashInspection,
} from "./useStashInspection";

const commitFileDiffLoader = createDeferredLoader(() =>
	import("../CommitFileDiff/CommitFileDiffView").then(
		(module) => module.CommitFileDiffView,
	),
);

type StashInspectionDialogProps = {
	finalFocus?: RefObject<HTMLElement | null>;
	onClose: () => void;
	repositoryId: string;
	stash: RepositoryStashItem | null;
};

export function StashInspectionDialog(props: StashInspectionDialogProps) {
	return (
		<Dialog
			onOpenChange={(open) => !open && props.onClose()}
			open={props.stash !== null}
		>
			<DialogContent
				className="grid h-[min(760px,calc(100%-2rem))] w-[min(1240px,calc(100%-2rem))] max-w-none grid-rows-[auto_minmax(0,1fr)] gap-0 overflow-hidden p-0 sm:max-w-none"
				finalFocus={props.finalFocus}
			>
				<StashInspectionDialogContent
					{...props}
					key={props.stash?.commitHash ?? "closed"}
				/>
			</DialogContent>
		</Dialog>
	);
}

function StashInspectionDialogContent({
	repositoryId,
	stash,
}: StashInspectionDialogProps) {
	const reduceMotion = useReducedMotion();
	const inspection = useStashInspection(repositoryId, stash);
	const [selected, setSelected] = useState<StashInspectionFile | null>(null);

	return (
		<>
			<DialogHeader className="min-w-0 border-b px-5 py-3 pr-12">
				<DialogTitle className="flex items-center gap-2">
					<Archive aria-hidden="true" className="size-4 text-primary" />
					Inspect {stash?.selector}
				</DialogTitle>
				<DialogDescription
					className="truncate"
					title={`${stash?.message || "Stashed working changes"} · Read-only`}
				>
					{stash?.message || "Stashed working changes"} · Read-only
				</DialogDescription>
			</DialogHeader>
			<div
				className="grid min-h-0 min-w-0 grid-rows-[minmax(128px,35%)_minmax(0,1fr)] min-[960px]:grid-cols-[minmax(230px,320px)_minmax(0,1fr)] min-[960px]:grid-rows-1"
				data-stash-inspection-layout
			>
				<aside className="flex min-h-0 flex-col border-b bg-card/40 min-[960px]:border-r min-[960px]:border-b-0">
					<InspectionSummary state={inspection.state} />
					{inspection.state.status === "loaded" ? (
						<StashInspectionFileList
							files={inspection.state.files}
							onSelect={setSelected}
							selected={selected}
						/>
					) : null}
					{inspection.state.status === "error" ? (
						<div
							role="alert"
							className="m-3 rounded-md border border-destructive/40 bg-card p-3 text-sm text-foreground"
						>
							<p>{inspection.state.message}</p>
							<Button
								className="mt-3"
								onClick={inspection.retry}
								size="sm"
								variant="outline"
							>
								Retry
							</Button>
						</div>
					) : null}
				</aside>
				<div className="relative min-h-0 min-w-0 overflow-hidden bg-background">
					<AnimatePresence initial={false} mode="wait">
						{selected ? (
							<motion.div
								animate={{ opacity: 1, x: 0 }}
								className="absolute inset-0 flex min-h-0"
								exit={{ opacity: 0, x: reduceMotion ? 0 : 12 }}
								initial={{ opacity: 0, x: reduceMotion ? 0 : 12 }}
								key={`${selected.commitHash}:${selected.file.path}`}
								transition={{ duration: reduceMotion ? 0 : 0.16 }}
							>
								<DeferredPrimaryOverlay
									fallback={<DiffLoading />}
									loader={commitFileDiffLoader}
									props={{
										commitHash: selected.commitHash,
										file: selected.file,
										onClose: () => setSelected(null),
										parentIndex: 0,
										repositoryId,
									}}
								/>
							</motion.div>
						) : (
							<EmptyInspection key="empty" />
						)}
					</AnimatePresence>
				</div>
			</div>
		</>
	);
}

function InspectionSummary({
	state,
}: {
	state: ReturnType<typeof useStashInspection>["state"];
}) {
	if (state.status === "loading" || state.status === "idle") {
		return (
			<div
				role="status"
				aria-label="Reading stash"
				className="h-12 motion-safe:animate-pulse border-b bg-muted/60"
			/>
		);
	}
	if (state.status !== "loaded") return null;
	const additions =
		state.tracked.stats.additions + (state.untracked?.stats.additions ?? 0);
	const deletions =
		state.tracked.stats.deletions + (state.untracked?.stats.deletions ?? 0);
	return (
		<div className="flex h-12 shrink-0 items-center gap-2 border-b px-3 text-xs text-muted-foreground">
			<span>
				{state.files.length} {state.files.length === 1 ? "file" : "files"}
			</span>
			<span className="text-emerald-800 dark:text-emerald-400">
				+{additions}
			</span>
			<span className="text-red-800 dark:text-red-400">-{deletions}</span>
			{state.untracked?.changedFiles.length ? (
				<span className="ml-auto">Includes untracked</span>
			) : null}
		</div>
	);
}

function DiffLoading() {
	return (
		<div
			aria-label="Preparing stashed file diff"
			className="grid h-full flex-1 place-items-center text-xs text-muted-foreground"
			role="status"
		>
			Preparing diff…
		</div>
	);
}

function EmptyInspection() {
	return (
		<motion.div
			animate={{ opacity: 1 }}
			className="grid h-full place-items-center p-6 text-center"
			initial={{ opacity: 0 }}
		>
			<div>
				<FileSearch
					aria-hidden="true"
					className="mx-auto size-8 text-primary"
				/>
				<p className="mt-3 font-medium">Choose a stashed file</p>
				<p className="mt-1 text-xs text-muted-foreground">
					Inspect its exact diff without changing the working tree.
				</p>
			</div>
		</motion.div>
	);
}
