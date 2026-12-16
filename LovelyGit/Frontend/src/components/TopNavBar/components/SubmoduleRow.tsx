import { useId } from "react";
import {
	Box,
	LoaderCircle,
	RefreshCw,
	Unplug,
	WandSparkles,
} from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import type { GitSubmodule, SubmoduleAction } from "@/generated/types";
import { gitTextForDisplay } from "@/lib/gitTextDisplay";
import { motion, useReducedMotion } from "@/lib/motion";

export function SubmoduleRow({
	animateRow = true,
	busy,
	busyAction,
	disabled,
	onDeinitialize,
	onRun,
	position,
	submodule,
}: {
	animateRow?: boolean;
	busy: boolean;
	busyAction?: SubmoduleAction | null;
	disabled: boolean;
	onDeinitialize: () => void;
	onRun: (action: SubmoduleAction) => void;
	position?: {
		index: number;
		measureElement: (node: Element | null) => void;
		start: number;
	};
	submodule: GitSubmodule;
}) {
	const pathId = useId();
	const name = gitTextForDisplay(submodule.name);
	const path = gitTextForDisplay(submodule.path);
	const url = gitTextForDisplay(
		submodule.url.replace(/^(https?:\/\/)[^/]*@/i, "$1").split(/[?#]/)[0],
	);
	const canRemove = submodule.state === "Current" && !!submodule.reviewId;
	const uninitialized = submodule.state === "Uninitialized";
	const reduceMotion = useReducedMotion();
	const shouldAnimate = animateRow && !reduceMotion;
	return (
		<motion.article
			aria-label={name}
			aria-busy={busy}
			animate={{ y: 0 }}
			className="grid min-w-0 grid-cols-1 gap-3 rounded-lg border bg-card p-3"
			data-index={position?.index}
			initial={shouldAnimate ? { y: 6 } : false}
			layout={shouldAnimate}
			ref={position?.measureElement}
			style={
				position
					? {
							left: 0,
							position: "absolute",
							right: 0,
							top: position.start,
						}
					: undefined
			}
		>
			<div className="flex min-w-0 items-start gap-3">
				<Box className="mt-0.5 size-5 shrink-0 text-primary" />
				<div className="min-w-0 flex-1">
					<div className="flex items-center gap-2">
						<span title={name} className="truncate font-medium">
							{name}
						</span>
						<StateBadge state={submodule.state} />
					</div>
					<div
						id={pathId}
						title={path}
						className="truncate font-mono text-muted-foreground text-xs"
					>
						{path}
					</div>
					<div className="truncate text-muted-foreground text-xs" title={url}>
						{url}
					</div>
				</div>
			</div>
			<div className="flex flex-wrap items-center justify-end gap-2">
				<span className="mr-auto font-mono text-xs text-muted-foreground">
					{!uninitialized && submodule.currentCommit && (
						<span title={submodule.currentCommit}>
							{submodule.currentCommit.slice(0, 8)}
						</span>
					)}
					{(uninitialized ||
						submodule.currentCommit !== submodule.expectedCommit) &&
						submodule.expectedCommit && (
							<span title={submodule.expectedCommit}>
								{" "}
								HEAD {submodule.expectedCommit.slice(0, 8)}
							</span>
						)}
				</span>
				{uninitialized ? (
					<Button
						aria-describedby={pathId}
						disabled={disabled}
						onClick={() => onRun("Initialize")}
						size="sm"
					>
						{busy && busyAction === "Initialize" ? (
							<LoaderCircle className="motion-safe:animate-spin" />
						) : (
							<WandSparkles />
						)}
						Initialize
					</Button>
				) : (
					<>
						<Button
							aria-describedby={pathId}
							disabled={disabled}
							onClick={() => onRun("Synchronize")}
							size="sm"
							variant="outline"
						>
							{busy && busyAction === "Synchronize" ? (
								<LoaderCircle className="motion-safe:animate-spin" />
							) : (
								<RefreshCw />
							)}{" "}
							Sync URLs
						</Button>
						<Button
							aria-describedby={pathId}
							disabled={disabled}
							onClick={() => onRun("Update")}
							size="sm"
						>
							{busy && busyAction === "Update" ? (
								<LoaderCircle className="motion-safe:animate-spin" />
							) : (
								<RefreshCw />
							)}
							Update
						</Button>
						<Button
							aria-describedby={pathId}
							aria-label={`Deinitialize ${name}`}
							disabled={disabled || !canRemove}
							onClick={onDeinitialize}
							size="sm"
							className="text-foreground focus-visible:outline-2 focus-visible:outline-ring"
							variant="destructive"
						>
							<Unplug /> Deinitialize…
						</Button>
					</>
				)}
			</div>
			{!uninitialized && !canRemove && (
				<p className="text-xs text-muted-foreground">
					{submodule.state === "DifferentCommit"
						? "Save local commits before returning to the recorded commit to deinitialize."
						: "Refresh to verify the recorded checkout before deinitializing."}
				</p>
			)}
		</motion.article>
	);
}

function StateBadge({ state }: { state: GitSubmodule["state"] }) {
	const label =
		state === "DifferentCommit"
			? "Different commit"
			: state === "MissingFromHead"
				? "Not in HEAD"
				: state;
	return (
		<span className="shrink-0 rounded-full bg-secondary px-2 py-0.5 text-[10px] text-secondary-foreground">
			{label}
		</span>
	);
}
