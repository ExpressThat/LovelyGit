import { LoaderCircle, Play, X } from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import type { GitRepositoryOperationKind } from "@/generated/types";
import { RepositoryOperationIcon } from "./RepositoryOperationPresentation";

export function RepositoryOperationStatus({
	conflictCount,
	error,
	isBusy,
	label,
	onAbort,
	onContinue,
	operation,
}: {
	conflictCount: number;
	error: string | null;
	isBusy: boolean;
	label: string;
	onAbort: () => void;
	onContinue: () => void;
	operation: GitRepositoryOperationKind | null;
}) {
	const statusMessage =
		conflictCount > 0
			? `Resolve and stage ${conflictCount} conflicted ${conflictCount === 1 ? "file" : "files"} before continuing.`
			: "Continue to apply the staged resolution, or abort to restore the branch.";
	const continueLabel =
		conflictCount > 0
			? "Resolve and stage all conflicts before continuing"
			: `Continue ${label.toLowerCase()}`;
	const abortLabel = `Abort ${label.toLowerCase()}`;

	return (
		<div className="flex flex-wrap items-center gap-2 rounded-lg border border-primary/30 bg-primary/5 px-3 py-2">
			<div
				aria-label={`${label} in progress`}
				className="flex min-w-0 flex-1 items-center gap-2"
				role="status"
			>
				{operation ? <RepositoryOperationIcon operation={operation} /> : null}
				<div className="min-w-0 flex-1">
					<p className="font-medium text-xs">{label} in progress</p>
					<p
						className="truncate text-muted-foreground text-[11px]"
						title={statusMessage}
					>
						{statusMessage}
					</p>
				</div>
			</div>
			<div className="ml-auto flex shrink-0 gap-1.5">
				<Button
					aria-label={abortLabel}
					disabled={isBusy}
					onClick={onAbort}
					size="sm"
					title={abortLabel}
					type="button"
					variant="outline"
				>
					<X aria-hidden="true" />
					Abort
				</Button>
				<Button
					aria-label={continueLabel}
					disabled={isBusy || conflictCount > 0}
					onClick={onContinue}
					size="sm"
					title={continueLabel}
					type="button"
				>
					{isBusy ? (
						<LoaderCircle aria-hidden="true" className="animate-spin" />
					) : (
						<Play aria-hidden="true" />
					)}
					Continue
				</Button>
			</div>
			{error ? (
				<p className="w-full text-destructive text-xs" role="alert">
					{error}
				</p>
			) : null}
		</div>
	);
}
