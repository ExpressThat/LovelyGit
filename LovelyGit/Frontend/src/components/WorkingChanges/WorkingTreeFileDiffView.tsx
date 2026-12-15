import { useLayoutEffect, useRef } from "react";
import { Check } from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import type {
	CommitFileDiffLine,
	WorkingTreeChangedFile,
} from "@/generated/types";
import { useSetting } from "@/lib/settings/settingsStore";
import { DiffContent } from "../CommitFileDiff/DiffContent";
import { FinalNewlineNotice } from "../CommitFileDiff/FinalNewlineNotice";
import { useWorkingDiff } from "./useWorkingDiff";
import { WorkingTreeDiffHeader } from "./WorkingTreeDiffHeader";
import { canMovePartialLines, LoadingDiff } from "./WorkingTreeFileDiffHelpers";

type Props = {
	file: WorkingTreeChangedFile;
	onChange?: () => Promise<void> | void;
	onClose: () => void;
	repositoryId: string;
};

export function WorkingTreeFileDiffView(props: Props) {
	const { file, repositoryId } = props;
	return (
		<WorkingDiffSession
			key={JSON.stringify([repositoryId, file.group, file.path, file.oldPath])}
			{...props}
		/>
	);
}

function WorkingDiffSession({ file, onChange, onClose, repositoryId }: Props) {
	const contextLines = useSetting("CommitDiffContextLines");
	const lineDisplayMode = useSetting("CommitDiffLineDisplayMode");
	const wrapLines = useSetting("CommitDiffWrapLines");
	const {
		state,
		currentFile,
		busy,
		move,
		retry,
		success,
		listError,
		refreshList,
	} = useWorkingDiff(repositoryId, file, onChange);
	const stage =
		canMovePartialLines(currentFile) && currentFile.group !== "Staged";
	const unstage =
		canMovePartialLines(currentFile) && currentFile.group === "Staged";
	const panel = useRef<HTMLDivElement>(null);
	const position = useRef<number | null>(null);
	const run = (kind: "stage" | "unstage", lines: CommitFileDiffLine[]) => {
		const body = panel.current;
		position.current =
			body?.querySelector<HTMLElement>("[data-diff-scroll-viewport]")
				?.scrollTop ?? 0;
		body?.focus({ preventScroll: true });
		void move(kind, lines);
	};

	useLayoutEffect(() => {
		const body = panel.current;
		if (
			!body ||
			position.current === null ||
			busy ||
			state.status === "loading"
		)
			return;
		const restore = () => {
			const target = body.querySelector<HTMLElement>(
				"[data-diff-scroll-viewport], [data-diff-next]",
			);
			if (!target) return false;
			if (target.hasAttribute("data-diff-scroll-viewport"))
				target.scrollTop = position.current ?? 0;
			if (body.ownerDocument.activeElement === body)
				target.focus({ preventScroll: true });
			position.current = null;
			return true;
		};
		if (restore()) return;
		// Compact rows mount after decompression.
		const observer = new MutationObserver(() => {
			if (restore()) observer.disconnect();
		});
		observer.observe(body, { childList: true, subtree: true });
		return () => observer.disconnect();
	}, [state.status, busy]);

	return (
		<section className="flex h-full min-w-0 flex-1 flex-col overflow-hidden border-l bg-background text-foreground">
			<WorkingTreeDiffHeader
				complete={state.status === "complete"}
				file={currentFile}
				isBinary={
					state.status === "loaded" ? state.diff.isBinary : currentFile.isBinary
				}
				onClose={onClose}
			/>
			{state.status === "loaded" ? (
				<FinalNewlineNotice diff={state.diff} />
			) : null}
			<div role="status" className="sr-only">
				{busy
					? "Updating selection…"
					: state.status === "loading"
						? "Loading diff…"
						: state.status === "complete"
							? state.message
							: state.status === "loaded"
								? success
								: null}
			</div>
			{listError && (
				<div className="flex items-center justify-between gap-2 border-b bg-card px-3 py-2 text-sm">
					<span role="alert">
						Git updated the index. Couldn’t refresh the file list.
					</span>
					<Button size="sm" variant="outline" onClick={refreshList}>
						Refresh list
					</Button>
				</div>
			)}
			<div
				ref={panel}
				tabIndex={-1}
				aria-busy={busy || state.status === "loading"}
				className="min-h-0 flex-1 overflow-hidden outline-none"
			>
				{state.status === "loading" ? <LoadingDiff /> : null}
				{state.status === "error" && (
					<div className="m-4 rounded-md border border-destructive/40 bg-card p-3 text-sm">
						<p role="alert">{state.message}</p>
						<Button
							data-diff-next=""
							className="mt-3"
							onClick={() => {
								panel.current?.focus();
								position.current ??= 0;
								retry();
							}}
							size="sm"
							type="button"
							variant="outline"
						>
							Retry
						</Button>
					</div>
				)}
				{state.status === "complete" && (
					<div className="flex h-full flex-col items-center justify-center gap-3 p-4 text-center">
						<span className="rounded-full bg-muted p-3 text-primary motion-safe:animate-in motion-safe:zoom-in-90">
							<Check aria-hidden="true" size={20} />
						</span>
						<h2 className="text-sm font-semibold">{state.message}</h2>
						<p className="text-sm text-muted-foreground">
							No more changes to show for this file.
						</p>
						<Button
							data-diff-next=""
							type="button"
							variant="outline"
							size="sm"
							onClick={onClose}
						>
							Back to working changes
						</Button>
					</div>
				)}
				{state.status === "loaded" && (
					<DiffContent
						contextLines={contextLines}
						diff={state.diff}
						isLineActionBusy={busy}
						lineDisplayMode={lineDisplayMode}
						onStageLine={stage ? (line) => run("stage", [line]) : undefined}
						onStageHunk={stage ? (lines) => run("stage", lines) : undefined}
						onUnstageLine={
							unstage ? (line) => run("unstage", [line]) : undefined
						}
						onUnstageHunk={
							unstage ? (lines) => run("unstage", lines) : undefined
						}
						wrapLines={wrapLines}
					/>
				)}
			</div>
		</section>
	);
}
