import { useEffect, useRef, useState } from "react";
import {
	Archive,
	LoaderCircle,
	RefreshCw,
} from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import {
	Dialog,
	DialogContent,
	DialogDescription,
	DialogHeader,
	DialogTitle,
	DialogTrigger,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { type RepositoryStashItem, StashAction } from "@/generated/types";
import { BranchFromStashDialog } from "./BranchFromStashDialog";
import { DropStashDialog } from "./DropStashDialog";
import { StashInspectionDialog } from "./StashInspectionDialog";
import { StashList } from "./StashList";
import { StashScopeControl } from "./StashScopeControl";
import { useStashDialog } from "./useStashDialog";

type StashDialogProps = {
	canCreate: boolean;
	onCreateSuccess?: (
		selectedOnly: boolean,
		paths: string[],
		includeUntracked: boolean,
	) => void;
	onOpenChange?: (open: boolean) => void;
	onRepositoryChanged: () => Promise<void> | void;
	open?: boolean;
	repositoryId: string;
	selectedPaths?: string[];
	showTrigger?: boolean;
};
export function StashDialog(props: StashDialogProps) {
	return <RepositoryStashDialog key={props.repositoryId} {...props} />;
}
function RepositoryStashDialog({
	canCreate,
	onCreateSuccess,
	onOpenChange,
	onRepositoryChanged,
	open: controlledOpen,
	repositoryId,
	selectedPaths = [],
	showTrigger = true,
}: StashDialogProps) {
	const [selectedOnly, setSelectedOnly] = useState(
		() => selectedPaths.length > 0,
	);

	const stash = useStashDialog(
		repositoryId,
		onRepositoryChanged,
		controlledOpen === undefined || !onOpenChange
			? undefined
			: { onOpenChange, open: controlledOpen },
		selectedOnly,
		selectedOnly ? selectedPaths : [],
		onCreateSuccess,
	);
	const [inspectionTarget, setInspectionTarget] =
		useState<RepositoryStashItem | null>(null);
	const actionFocusRef = useRef<HTMLElement>(null);
	const {
		busyAction,
		includeUntracked,
		message,
		open,
		restoreIndex,
		runAction,
	} = stash;
	useEffect(() => {
		if (!open) setSelectedOnly(selectedPaths.length > 0);
	}, [open, selectedPaths.length]);

	return (
		<Dialog open={open} onOpenChange={stash.setOpen}>
			{showTrigger ? (
				<DialogTrigger
					render={
						<Button
							className="h-7 gap-1.5 px-2 text-xs"
							size="sm"
							variant="outline"
						/>
					}
				>
					<Archive aria-hidden="true" className="size-3.5" />
					Stash
				</DialogTrigger>
			) : null}
			<DialogContent className="grid h-[min(580px,calc(100%-2rem))] grid-rows-[auto_auto_minmax(15rem,1fr)] gap-0 overflow-y-auto p-0 sm:max-w-xl">
				<DialogHeader className="border-b px-5 py-4">
					<DialogTitle>Stashes</DialogTitle>
					<DialogDescription>
						Set work aside without committing, then restore it when you are
						ready.
					</DialogDescription>
				</DialogHeader>
				<section className="grid gap-3 border-b bg-card/40 px-5 py-4">
					<div className="grid gap-2">
						<label className="text-sm font-medium" htmlFor="stash-message">
							Message{" "}
							<span className="font-normal text-muted-foreground">
								optional
							</span>
						</label>
						<Input
							aria-label="Message optional"
							id="stash-message"
							onChange={(event) => stash.setMessage(event.currentTarget.value)}
							onInput={(event) => stash.setMessage(event.currentTarget.value)}
							placeholder="What are you setting aside?"
							value={message}
						/>
					</div>
					<StashScopeControl
						onSelectedOnlyChange={setSelectedOnly}
						selectedCount={selectedPaths.length}
						selectedOnly={selectedOnly}
					/>
					<div className="flex flex-wrap items-center justify-between gap-3">
						<label
							className="flex items-center gap-2 text-sm"
							htmlFor="stash-untracked"
						>
							<Checkbox
								aria-label="Include untracked files"
								checked={includeUntracked}
								id="stash-untracked"
								onCheckedChange={stash.setIncludeUntracked}
							/>
							Include untracked files
						</label>
						<Button
							disabled={
								!canCreate ||
								!!stash.loadError ||
								busyAction !== null ||
								(selectedOnly && selectedPaths.length === 0)
							}
							onClick={() => void runAction(StashAction.Create)}
							size="sm"
						>
							{busyAction === StashAction.Create ? (
								<LoaderCircle
									aria-hidden="true"
									className="motion-safe:animate-spin"
								/>
							) : (
								<Archive aria-hidden="true" />
							)}
							Stash changes
						</Button>
					</div>
				</section>
				<section className="grid min-h-0 grid-rows-[auto_minmax(0,1fr)] px-5 py-4">
					<div className="mb-3 flex flex-wrap items-center justify-between gap-3">
						<div className="flex items-center gap-1">
							<h3 className="font-medium">Saved stashes</h3>
							<Button
								ref={stash.reloadRef}
								aria-label="Reload saved stashes"
								title="Reload saved stashes"
								size="icon-sm"
								variant="ghost"
								disabled={stash.isLoading || !!busyAction}
								onClick={() => void stash.reload()}
							>
								<RefreshCw aria-hidden="true" />
							</Button>
						</div>
						<label
							className="flex items-center gap-2 text-xs"
							htmlFor="stash-index"
						>
							<Checkbox
								aria-label="Restore staged state"
								checked={restoreIndex}
								id="stash-index"
								onCheckedChange={stash.setRestoreIndex}
							/>
							Restore staged state
						</label>
					</div>
					<StashList
						applied={stash.applied}
						recovery={stash.recovery}
						notice={stash.notice}
						busyAction={busyAction}
						isLoading={stash.isLoading}
						loadError={stash.loadError}
						onApply={(item) => void runAction(StashAction.Apply, item)}
						onBranch={(item) => {
							actionFocusRef.current = document.activeElement as HTMLElement;
							stash.setBranchTarget(item);
						}}
						onDrop={(item) => {
							actionFocusRef.current = document.activeElement as HTMLElement;
							stash.setDropTarget(item);
						}}
						onInspect={(item) => {
							actionFocusRef.current = document.activeElement as HTMLElement;
							setInspectionTarget(item);
						}}
						onPop={(item) => void runAction(StashAction.Pop, item)}
						stashes={stash.stashes}
					/>
				</section>
			</DialogContent>
			<DropStashDialog
				busyAction={busyAction}
				finalFocus={actionFocusRef}
				onConfirm={(target) => void runAction(StashAction.Drop, target)}
				onTargetChange={stash.setDropTarget}
				target={stash.dropTarget}
			/>
			<BranchFromStashDialog
				branchNames={stash.branchNames}
				finalFocus={stash.recovery ? stash.reloadRef : actionFocusRef}
				isBusy={busyAction === StashAction.Branch}
				onClose={() => stash.setBranchTarget(null)}
				onConfirm={(branchName) =>
					void runAction(
						StashAction.Branch,
						stash.branchTarget ?? undefined,
						branchName,
					)
				}
				stash={stash.branchTarget}
			/>
			<StashInspectionDialog
				finalFocus={actionFocusRef}
				onClose={() => setInspectionTarget(null)}
				repositoryId={repositoryId}
				stash={inspectionTarget}
			/>
		</Dialog>
	);
}
