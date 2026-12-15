import { useEffect, useRef, useState } from "react";
import type {
	CommitFileDiffLine,
	CommitFileDiffResponse,
	WorkingTreeChangedFile,
} from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { useSetting } from "@/lib/settings/settingsStore";
import {
	moveWorkingTreeHunk,
	moveWorkingTreeLine,
} from "./WorkingTreePartialStageCommands";

type State =
	| { status: "loading" }
	| { status: "error"; message: string }
	| { status: "loaded"; diff: CommitFileDiffResponse }
	| { status: "complete"; message: string };

type Action = "stage" | "unstage";
type Request = { phase: "read" | "writing" | "stopped"; success?: string };

export function useWorkingDiff(
	repositoryId: string,
	file: WorkingTreeChangedFile,
	onChange?: () => Promise<void> | void,
) {
	const viewMode = useSetting("CommitDiffViewMode");
	const ignoreWhitespace = useSetting("CommitDiffIgnoreWhitespace");
	const [state, setState] = useState<State>({ status: "loading" });
	const [group, setGroup] = useState(file.group);
	const [request, setRequest] = useState<Request>({ phase: "read" });
	const [listError, setListError] = useState(false);
	const listVersion = useRef(0);
	const writing = useRef(false);
	const { path, oldPath } = file;
	const status = state.status === "loaded" ? state.diff.status : file.status;
	const currentFile = { ...file, group, status };

	useEffect(() => {
		if (request.phase !== "read") return;
		let active = true;
		setState({ status: "loading" });
		sendRequestWithResponse({
			commandType: "GetWorkingTreeFileDiff",
			arguments: {
				path,
				oldPath,
				group,
				ignoreWhitespace,
				repositoryId,
				viewMode,
			},
		})
			.then((diff) => {
				if (!active) return;
				if (!diff) throw new Error("File diff was empty.");
				if (
					request.success &&
					!diff.hasDifferences &&
					!diff.isBinary &&
					!diff.isTruncated
				) {
					setState({ status: "complete", message: request.success });
				} else setState({ status: "loaded", diff });
			})
			.catch((error: unknown) => {
				if (!active) return;
				const detail =
					error instanceof Error
						? error.message
						: "Failed to load working file diff.";
				const message = request.success
					? `${request.success}. Couldn’t refresh the diff. ${detail}`
					: detail;
				setState({ status: "error", message });
			});
		return () => {
			active = false;
		};
	}, [group, ignoreWhitespace, oldPath, path, repositoryId, request, viewMode]);

	async function refreshList() {
		const version = ++listVersion.current;
		setListError(false);
		try {
			await onChange?.();
		} catch {
			if (listVersion.current === version) setListError(true);
		}
	}

	async function move(kind: Action, lines: CommitFileDiffLine[]) {
		if (writing.current || state.status !== "loaded" || !lines.length) return;
		writing.current = true;
		setRequest({ phase: "writing" });
		const diff = state.diff;
		try {
			if (lines.length === 1)
				await moveWorkingTreeLine(
					kind,
					repositoryId,
					currentFile,
					diff,
					lines[0],
				);
			else
				await moveWorkingTreeHunk(kind, repositoryId, currentFile, diff, lines);
		} catch (error) {
			setRequest({ phase: "stopped" });
			setState({
				status: "error",
				message:
					error instanceof Error
						? error.message
						: `Failed to ${kind} selection.`,
			});
			return;
		} finally {
			writing.current = false;
		}

		void refreshList();
		const success =
			kind === "stage" ? "Selection staged" : "Selection unstaged";
		// A full deletion or the last line of a staged addition removes the index
		// entry. No comparison for the original group exists in either case.
		const removesEntry =
			(group === "Staged" && diff.status === "Added") ||
			(group === "Unstaged" && diff.status === "Deleted");
		if (
			removesEntry &&
			lines.length === (diff.compactLineCount || diff.lines.length)
		) {
			setRequest({ phase: "stopped" });
			setState({ status: "complete", message: success });
			return;
		}
		if (group === "Untracked") setGroup("Unstaged");
		setState({ status: "loading" });
		setRequest({ phase: "read", success });
	}

	return {
		state,
		currentFile,
		move,
		listError,
		refreshList,
		busy: request.phase === "writing",
		success: request.success,
		retry: () => setRequest({ phase: "read", success: request.success }),
	};
}
