import { useId, useLayoutEffect, useRef, useState } from "react";
import { FolderOpen, LoaderCircle } from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { sendRequestWithResponse } from "@/lib/commands";
import { nativeDialogTimeoutMs } from "@/lib/nativeDialogTimeout";
import { useRepositoryContext } from "@/lib/repositoryContext";

type Operation = "browse" | "reconnect";

export function LocateRepositoryForm({
	checking,
	repositoryId,
	previousPath,
	onCancel,
	onReconnected,
}: {
	checking: boolean;
	repositoryId: string;
	previousPath: string;
	onCancel: () => void;
	onReconnected: () => void;
}) {
	const { reconcileMovedRepository } = useRepositoryContext();
	const [path, setPath] = useState("");
	const [operation, setOperation] = useState<Operation | null>(null);
	const [error, setError] = useState<string | null>(null);
	const locked = useRef(false);
	const mounted = useRef(false);
	const input = useRef<HTMLInputElement>(null);
	const pathId = useId();
	const hintId = useId();
	const errorId = useId();
	const busy = operation !== null;
	const canSubmit =
		!busy && !checking && !!path.trim() && path.trim() !== previousPath;
	useLayoutEffect(() => {
		mounted.current = true;
		return () => {
			mounted.current = false;
		};
	}, []);
	useLayoutEffect(() => {
		if (!operation) input.current?.focus();
	}, [operation]);

	const run = async (action: Operation) => {
		if (locked.current || (action === "reconnect" && !canSubmit)) return;
		locked.current = true;
		setOperation(action);
		setError(null);
		try {
			if (action === "browse") {
				const choice = await sendRequestWithResponse(
					{ commandType: "ChooseMovedRepository" },
					{ timeoutMs: nativeDialogTimeoutMs },
				);
				if (choice?.parentPath) setPath(choice.parentPath);
				return;
			}
			const updated = await sendRequestWithResponse({
				commandType: "ReconnectRepository",
				arguments: {
					knownRepositoryId: repositoryId,
					expectedPath: previousPath,
					newPath: path.trim(),
				},
			});
			if (!updated?.path || updated.id !== repositoryId) {
				throw new Error(
					"LovelyGit could not confirm the saved path. Reopen this tab to check it.",
				);
			}
			reconcileMovedRepository(updated, previousPath);
			if (mounted.current) onReconnected();
		} catch (failure) {
			setError(
				failure instanceof Error && failure.message
					? failure.message
					: action === "browse"
						? "Couldn’t open the folder picker. Enter the full path instead."
						: "Couldn’t reconnect this repository. Check the path and try again.",
			);
		} finally {
			locked.current = false;
			setOperation(null);
		}
	};

	return (
		<form
			className="mt-4 grid min-w-0 gap-2"
			aria-label="Locate repository"
			onSubmit={(event) => {
				event.preventDefault();
				void run("reconnect");
			}}
			onKeyDown={(event) => {
				if (event.key === "Escape" && !locked.current) {
					event.preventDefault();
					onCancel();
				}
			}}
		>
			<label htmlFor={pathId} className="font-medium text-sm">
				New repository folder
			</label>
			<div className="flex min-w-0 items-center gap-2">
				<Input
					id={pathId}
					ref={input}
					aria-describedby={error ? `${hintId} ${errorId}` : hintId}
					aria-invalid={!!error}
					disabled={busy}
					value={path}
					onInput={(event) => {
						setPath(event.currentTarget.value);
						setError(null);
					}}
					onChange={(event) => {
						setPath(event.currentTarget.value);
						setError(null);
					}}
					autoComplete="off"
					spellCheck={false}
					placeholder="Enter the full folder path"
				/>
				<Button
					type="button"
					variant="outline"
					disabled={busy}
					onClick={() => void run("browse")}
				>
					<FolderOpen aria-hidden="true" />
					Browse
				</Button>
			</div>
			<p id={hintId} className="text-sm text-muted-foreground">
				Choose the same repository at its new location. LovelyGit checks for Git
				metadata but can’t verify the history. Reconnecting changes only the
				saved path.
			</p>
			{path.trim() === previousPath && (
				<p role="status" className="text-sm">
					This is the saved path. Cancel and choose Try again to reopen it.
				</p>
			)}
			{error && (
				<p
					role="alert"
					id={errorId}
					className="text-sm text-destructive [overflow-wrap:anywhere]"
				>
					{error}
				</p>
			)}
			{busy && (
				<p className="sr-only" role="status">
					{operation === "browse"
						? "Choosing a folder"
						: "Reconnecting repository"}
				</p>
			)}
			<div className="mt-2 flex flex-wrap justify-end gap-2">
				<Button
					variant="ghost"
					disabled={busy}
					type="button"
					onClick={onCancel}
				>
					Cancel
				</Button>
				<Button disabled={!canSubmit} type="submit">
					{operation === "reconnect" && (
						<LoaderCircle
							aria-hidden="true"
							className="motion-safe:animate-spin"
						/>
					)}
					{operation === "reconnect" ? "Reconnecting…" : "Reconnect"}
				</Button>
			</div>
		</form>
	);
}
