import { type ReactNode, type Ref, useState } from "react";
import {
	MinusSquare,
	RefreshCw,
	SquareCheckBig,
} from "@/components/icons/lovelyIcons";
import type {
	WorkingTreeChangedFile,
	WorkingTreeChangesResponse,
} from "@/generated/types";

export function WorkingChangesSkeleton() {
	return (
		<div className="space-y-3 p-4" role="status">
			<span className="sr-only">Loading working changes…</span>
			<div className="h-4 w-36 animate-pulse motion-reduce:animate-none rounded bg-muted" />
			<div className="h-24 animate-pulse motion-reduce:animate-none rounded bg-muted" />
			<div className="h-32 animate-pulse motion-reduce:animate-none rounded bg-muted" />
		</div>
	);
}

export function WorkingChangesHeader({
	actions,
	isLoading,
	isStatusComplete = true,
	onRefresh,
	totalCount,
}: {
	actions?: ReactNode;
	isLoading: boolean;
	isStatusComplete?: boolean;
	onRefresh: () => Promise<void> | void;
	totalCount: number;
}) {
	return (
		<div className="flex items-center justify-between gap-3">
			<div>
				<div
					className="font-semibold text-foreground"
					role="status"
					aria-atomic="true"
					aria-live="polite"
				>
					{totalCount} {totalCount === 1 ? "change" : "changes"}
				</div>
				<div className="text-xs text-muted-foreground">
					{isStatusComplete
						? "Staged, working tree, and unmerged"
						: "Finding untracked files…"}
				</div>
			</div>
			<div className="flex items-center gap-2">
				{actions}
				<button
					aria-label="Refresh working changes"
					className="inline-flex size-7 items-center justify-center rounded-md text-muted-foreground hover:bg-accent hover:text-accent-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:pointer-events-none disabled:opacity-50"
					disabled={isLoading}
					onClick={() => {
						void Promise.resolve(onRefresh()).catch(() => undefined);
					}}
					type="button"
				>
					<RefreshCw
						aria-hidden="true"
						className={
							isLoading ? "animate-spin motion-reduce:animate-none" : ""
						}
						size={14}
					/>
				</button>
			</div>
		</div>
	);
}

export function BulkIndexActions({
	canStage,
	canUnstage,
	isBusy,
	onStageAll,
	onUnstageAll,
}: {
	canStage: boolean;
	canUnstage: boolean;
	isBusy: boolean;
	onStageAll: () => void;
	onUnstageAll: () => void;
}) {
	return (
		<div className="flex flex-wrap gap-2">
			<ActionButton
				disabled={isBusy || !canStage}
				icon={<SquareCheckBig aria-hidden="true" size={14} />}
				label="Stage all"
				onClick={onStageAll}
			/>
			<ActionButton
				disabled={isBusy || !canUnstage}
				icon={<MinusSquare aria-hidden="true" size={14} />}
				label="Unstage all"
				onClick={onUnstageAll}
			/>
		</div>
	);
}

export function ActionButton({
	ariaLabel,
	buttonRef,
	disabled,
	preserveFocus = false,
	icon,
	label,
	onClick,
}: {
	ariaLabel?: string;
	buttonRef?: Ref<HTMLButtonElement>;
	disabled: boolean;
	preserveFocus?: boolean;
	icon: ReactNode;
	label: string;
	onClick: () => void;
}) {
	const [focused, setFocused] = useState(false);
	// Native disabled drops focus. Keep an already focused action inert while
	// status refreshes, then resume normal tab order as soon as it is ready.
	const suspended = preserveFocus && focused && disabled;
	return (
		<button
			aria-label={ariaLabel}
			aria-disabled={suspended || undefined}
			className="inline-flex h-7 items-center gap-1.5 rounded-md border bg-background px-2 text-xs font-medium text-foreground hover:bg-accent hover:text-accent-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:pointer-events-none disabled:opacity-40 aria-disabled:pointer-events-none aria-disabled:opacity-40"
			disabled={disabled && !suspended}
			onBlur={preserveFocus ? () => setFocused(false) : undefined}
			onClick={disabled ? undefined : onClick}
			onFocus={preserveFocus ? () => setFocused(true) : undefined}
			ref={buttonRef}
			tabIndex={suspended ? -1 : undefined}
			type="button"
		>
			{icon}
			<span>{label}</span>
		</button>
	);
}

export function selectedFiles(
	files: WorkingTreeChangedFile[],
	selectedKeys: Set<string>,
) {
	return files.filter((file) => selectedKeys.has(fileKey(file)));
}

export function uniquePaths(files: WorkingTreeChangedFile[]) {
	return [...new Set(files.map((file) => file.path))];
}

export function selectedStashPaths(
	changes: WorkingTreeChangesResponse,
	selectedKeys: Set<string>,
) {
	return uniquePaths(
		selectedFiles(
			[...changes.staged, ...changes.unstaged, ...changes.untracked],
			selectedKeys,
		),
	);
}

export function fileKey(file: WorkingTreeChangedFile) {
	return `${file.group}:${file.status}:${file.path}`;
}
