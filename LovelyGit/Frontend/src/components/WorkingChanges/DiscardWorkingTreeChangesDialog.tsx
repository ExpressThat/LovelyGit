import { Trash2 } from "@/components/icons/lovelyIcons";
import {
	AlertDialog,
	AlertDialogAction,
	AlertDialogCancel,
	AlertDialogContent,
	AlertDialogDescription,
	AlertDialogFooter,
	AlertDialogHeader,
	AlertDialogMedia,
	AlertDialogTitle,
} from "@/components/ui/alert-dialog";
import type { WorkingTreeChangedFile } from "@/generated/types";
import {
	gitTextForAccessibleName,
	gitTextForDisplay,
} from "@/lib/gitTextDisplay";
import { workingTreeDisplayPath } from "./WorkingTreeFileDiffHelpers";

const previewLimit = 5;

export function DiscardWorkingTreeChangesDialog({
	files,
	isDiscarding,
	isOpen,
	isReviewing,
	reviewError,
	onConfirm,
	onOpenChange,
}: {
	files: WorkingTreeChangedFile[];
	isDiscarding: boolean;
	isOpen: boolean;
	isReviewing?: boolean;
	reviewError?: string | null;
	onConfirm: () => void;
	onOpenChange: (isOpen: boolean) => void;
}) {
	const remainingCount = Math.max(0, files.length - previewLimit);
	const { trackedCount, untrackedCount } = countDiscardKinds(files);

	return (
		<AlertDialog onOpenChange={onOpenChange} open={isOpen}>
			<AlertDialogContent>
				<AlertDialogHeader>
					<AlertDialogMedia className="bg-destructive/10 text-destructive">
						<Trash2 aria-hidden="true" />
					</AlertDialogMedia>
					<AlertDialogTitle>
						Discard {files.length.toLocaleString()}{" "}
						{files.length === 1 ? "change" : "changes"}?
					</AlertDialogTitle>
					<AlertDialogDescription>
						{discardDescription(trackedCount, untrackedCount)}
					</AlertDialogDescription>
				</AlertDialogHeader>
				<ul
					aria-label="Changes that will be discarded"
					className="custom-scrollbar max-h-36 space-y-1 overflow-auto rounded-md border bg-card p-2 text-xs"
					// biome-ignore lint/a11y/noRedundantRoles: WebView2 drops list semantics after the app's CSS reset.
					role="list"
				>
					{files.slice(0, previewLimit).map((file) => {
						const rawPath = workingTreeDisplayPath(file);
						const displayPath = gitTextForDisplay(rawPath);
						return (
							<li
								aria-label={gitTextForAccessibleName(rawPath)}
								className="truncate font-mono"
								key={`${file.group}:${file.path}`}
								// biome-ignore lint/a11y/noRedundantRoles: WebView2 also drops list-item semantics after the reset.
								role="listitem"
								title={displayPath}
							>
								{displayPath}
							</li>
						);
					})}
					{remainingCount > 0 ? (
						<li
							aria-label={`${remainingCount} additional changes not shown`}
							className="text-muted-foreground"
							// biome-ignore lint/a11y/noRedundantRoles: preserve the summary's list-item semantics in WebView2.
							role="listitem"
						>
							...and {remainingCount} more
						</li>
					) : null}
				</ul>
				{isReviewing && (
					<p role="status" className="text-sm text-muted-foreground">
						Checking the selected files…
					</p>
				)}
				{reviewError && (
					<p
						role="alert"
						className="text-sm text-foreground [overflow-wrap:anywhere]"
					>
						{reviewError} Cancel and refresh before trying again.
					</p>
				)}
				<AlertDialogFooter>
					<AlertDialogCancel disabled={isDiscarding}>Cancel</AlertDialogCancel>
					<AlertDialogAction
						className="text-foreground focus-visible:outline-2 focus-visible:outline-ring"
						disabled={
							isDiscarding || isReviewing || !!reviewError || files.length === 0
						}
						onClick={onConfirm}
						variant="destructive"
					>
						{isDiscarding ? "Discarding" : "Discard changes"}
					</AlertDialogAction>
				</AlertDialogFooter>
			</AlertDialogContent>
		</AlertDialog>
	);
}

function countDiscardKinds(files: WorkingTreeChangedFile[]) {
	let untrackedCount = 0;
	for (const file of files) {
		if (file.group === "Untracked") untrackedCount++;
	}
	return { trackedCount: files.length - untrackedCount, untrackedCount };
}

function discardDescription(trackedCount: number, untrackedCount: number) {
	if (trackedCount > 0 && untrackedCount > 0) {
		return `This will permanently discard changes in ${trackedCount.toLocaleString()} tracked ${fileLabel(trackedCount)} and delete ${untrackedCount.toLocaleString()} untracked ${fileLabel(untrackedCount)} from disk.`;
	}
	if (untrackedCount > 0) {
		return `This will permanently delete ${untrackedCount.toLocaleString()} untracked ${fileLabel(untrackedCount)} from disk.`;
	}
	return `This will permanently discard changes in ${trackedCount.toLocaleString()} tracked ${fileLabel(trackedCount)}.`;
}

function fileLabel(count: number) {
	return count === 1 ? "file" : "files";
}
