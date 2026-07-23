import { useEffect, useId, useLayoutEffect, useRef, useState } from "react";
import { RefreshCw } from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import type {
	CommitChangedFile,
	CommitFileDiffResponse,
} from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import {
	cacheCommitFileDiffViews,
	commitFileDiffCacheKey,
	getCachedCommitFileDiff,
} from "@/lib/commitFileDiffCache";
import { useSetting } from "@/lib/settings/settingsStore";
import { CommitFileDiffHeader } from "./CommitFileDiffHeader";
import { DiffContent, LoadingDiff } from "./DiffContent";
import { FinalNewlineNotice } from "./FinalNewlineNotice";

type DiffState =
	| { status: "loading" }
	| { status: "error"; message: string }
	| { status: "loaded"; diff: CommitFileDiffResponse };

export function CommitFileDiffView({
	commitHash,
	comparisonCommitHash,
	file,
	onClose,
	parentIndex,
	repositoryId,
	showFileStats = true,
}: {
	commitHash: string;
	comparisonCommitHash?: string | null;
	file: CommitChangedFile;
	onClose: () => void;
	parentIndex: number;
	repositoryId: string;
	showFileStats?: boolean;
}) {
	const viewMode = useSetting("CommitDiffViewMode");
	const contextLines = useSetting("CommitDiffContextLines");
	const lineDisplayMode = useSetting("CommitDiffLineDisplayMode");
	const wrapLines = useSetting("CommitDiffWrapLines");
	const ignoreWhitespace = useSetting("CommitDiffIgnoreWhitespace");
	const [state, setState] = useState<DiffState>({ status: "loading" });
	const [retryToken, setRetryToken] = useState(0);
	const closeButtonRef = useRef<HTMLButtonElement>(null);
	const retryRequestKeyRef = useRef<string | null>(null);
	const titleId = useId();
	const requestKey = commitFileDiffCacheKey({
		commitHash,
		comparisonCommitHash,
		filePath: file.path,
		oldFilePath: file.oldPath,
		ignoreWhitespace,
		parentIndex,
		repositoryId,
		viewMode,
	});
	const alternateViewKey = commitFileDiffCacheKey({
		commitHash,
		comparisonCommitHash,
		filePath: file.path,
		oldFilePath: file.oldPath,
		ignoreWhitespace,
		parentIndex,
		repositoryId,
		viewMode: viewMode === "Combined" ? "SideBySide" : "Combined",
	});

	useLayoutEffect(() => {
		let isActive = true;
		const isExplicitRetry =
			retryToken > 0 && retryRequestKeyRef.current === requestKey;
		const cached = isExplicitRetry
			? undefined
			: getCachedCommitFileDiff(requestKey);
		if (cached) {
			setState({ status: "loaded", diff: cached });
			return () => {
				isActive = false;
			};
		}
		setState({ status: "loading" });

		sendRequestWithResponse({
			commandType: "GetCommitFileDiff",
			arguments: {
				commitHash,
				comparisonCommitHash: comparisonCommitHash ?? null,
				oldPath: file.oldPath,
				path: file.path,
				ignoreWhitespace,
				parentIndex,
				repositoryId,
				viewMode,
			},
		})
			.then((diff) => {
				if (!isActive) {
					return;
				}

				if (!diff) {
					setState({ status: "error", message: "File diff was empty." });
					return;
				}

				cacheCommitFileDiffViews(requestKey, alternateViewKey, diff);
				retryRequestKeyRef.current = null;
				setState({ status: "loaded", diff });
			})
			.catch((error: unknown) => {
				if (!isActive) {
					return;
				}

				setState({
					status: "error",
					message:
						error instanceof Error
							? error.message
							: "Failed to load file diff.",
				});
			});

		return () => {
			isActive = false;
		};
	}, [
		commitHash,
		alternateViewKey,
		comparisonCommitHash,
		file.oldPath,
		file.path,
		ignoreWhitespace,
		parentIndex,
		repositoryId,
		requestKey,
		viewMode,
		retryToken,
	]);

	useLayoutEffect(() => {
		const returnFocus =
			document.activeElement instanceof HTMLElement
				? document.activeElement
				: null;
		closeButtonRef.current?.focus();
		return () => returnFocus?.focus();
	}, []);

	useEffect(() => {
		const closeOnEscape = (event: KeyboardEvent) => {
			if (event.key !== "Escape" || event.defaultPrevented) {
				return;
			}
			event.preventDefault();
			onClose();
		};
		window.addEventListener("keydown", closeOnEscape);
		return () => window.removeEventListener("keydown", closeOnEscape);
	}, [onClose]);

	return (
		<section
			aria-labelledby={titleId}
			className="flex h-full min-w-0 flex-1 flex-col overflow-hidden border-l bg-background text-foreground"
		>
			<CommitFileDiffHeader
				closeButtonRef={closeButtonRef}
				file={file}
				onClose={onClose}
				showStats={showFileStats}
				titleId={titleId}
			/>
			{state.status === "loaded" ? (
				<FinalNewlineNotice diff={state.diff} />
			) : null}
			<div className="min-h-0 flex-1 overflow-hidden bg-background">
				{state.status === "loading" ? <LoadingDiff /> : null}
				{state.status === "error" ? (
					<div
						className="m-4 flex items-center justify-between gap-3 rounded-md border border-destructive/40 bg-destructive/10 p-3 text-sm text-destructive"
						role="alert"
					>
						<span>{state.message}</span>
						<Button
							className="shrink-0"
							onClick={() => {
								retryRequestKeyRef.current = requestKey;
								setRetryToken((token) => token + 1);
							}}
							size="sm"
							type="button"
							variant="outline"
						>
							<RefreshCw aria-hidden="true" className="size-4" />
							Retry
						</Button>
					</div>
				) : null}
				{state.status === "loaded" ? (
					<DiffContent
						contextLines={contextLines}
						diff={state.diff}
						lineDisplayMode={lineDisplayMode}
						wrapLines={wrapLines}
					/>
				) : null}
			</div>
		</section>
	);
}
