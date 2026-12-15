import { LoaderCircle, Play, X } from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import type { GitRepositoryOperationKind } from "@/generated/types";
import { RepositoryOperationIcon } from "./RepositoryOperationPresentation";

export function RepositoryOperationStatus({
	conflictCount,
	error,
	isBusy,
	isChecking,
	isAborting,
	label,
	onAbort,
	onContinue,
	operation,
}: {
	conflictCount: number;
	error: string | null;
	isBusy: boolean;
	isChecking?: boolean;
	isAborting?: boolean;
	label: string;
	onAbort: () => void;
	onContinue: () => void;
	operation: GitRepositoryOperationKind | null;
}) {
	const statusMessage =
		conflictCount > 0
			? `Resolve and stage ${conflictCount} conflicted ${conflictCount === 1 ? "file" : "files"} before continuing.`
			: "Continue to apply the staged resolution, or abort to stop this operation.";
	const continueLabel =
		conflictCount > 0
			? "Resolve and stage all conflicts before continuing"
			: `Continue ${label.toLowerCase()}`;
	const abortLabel = `Abort ${label.toLowerCase()}`;

	return (
		<div className="flex flex-wrap items-center gap-2 rounded-lg border border-primary/30 bg-primary/5 px-3 py-2">
			<div
				aria-label={`${label} in progress`}
				className="flex min-w-0 flex-1 basis-48 items-center gap-2"
				role="status"
			>
				{operation ? <RepositoryOperationIcon operation={operation} /> : null}
				<div className="min-w-0 flex-1">
					<p className="font-medium text-xs">{label} in progress</p>
					<p className="text-foreground text-xs" title={statusMessage}>
						{statusMessage}
					</p>
				</div>
			</div>
			<div className="ml-auto flex shrink-0 gap-1.5">
				<Button
					aria-label={abortLabel}
					disabled={isBusy || isChecking}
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
					disabled={isBusy || isChecking || conflictCount > 0}
					onClick={onContinue}
					size="sm"
					title={continueLabel}
					type="button"
				>
					{isBusy && !isAborting ? (
						<LoaderCircle
							aria-hidden="true"
							className="motion-safe:animate-spin"
						/>
					) : (
						<Play aria-hidden="true" />
					)}
					Continue
				</Button>
			</div>
			{error ? (
				<p
					className="w-full text-foreground text-xs [overflow-wrap:anywhere]"
					role="alert"
				>
					{error}
				</p>
			) : null}
		</div>
	);
}
