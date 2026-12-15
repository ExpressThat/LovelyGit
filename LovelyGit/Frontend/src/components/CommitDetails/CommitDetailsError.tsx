import type { RefObject } from "react";
import { AlertTriangle, RefreshCw } from "@/components/icons/lovelyIcons";

export function CommitDetailsError({
	className = "",
	message,
	onRetry,
	retryButtonRef,
	title,
}: {
	className?: string;
	message: string;
	onRetry: () => void;
	retryButtonRef: RefObject<HTMLButtonElement | null>;
	title: string;
}) {
	return (
		<div
			className={`rounded-md border border-destructive/40 bg-destructive/10 p-3 text-sm ${className}`}
			role="alert"
		>
			<div className="flex min-w-0 items-start gap-2.5">
				<AlertTriangle
					aria-hidden="true"
					className="mt-0.5 size-4 shrink-0 text-destructive"
				/>
				<div className="min-w-0 flex-1">
					<p className="font-medium text-foreground">{title}</p>
					<p className="mt-0.5 break-words text-muted-foreground text-xs [overflow-wrap:anywhere]">
						{message}
					</p>
				</div>
				<button
					className="inline-flex h-8 shrink-0 items-center gap-1.5 rounded-md border border-destructive/40 bg-background px-2.5 font-medium text-foreground text-xs hover:bg-accent hover:text-accent-foreground"
					onClick={onRetry}
					ref={retryButtonRef}
					type="button"
				>
					<RefreshCw aria-hidden="true" size={13} />
					Retry
				</button>
			</div>
		</div>
	);
}
