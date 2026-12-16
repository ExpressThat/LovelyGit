import { useEffect, useLayoutEffect, useRef, useState } from "react";
import { LovelySwitch } from "@/components/controls/LovelySwitch";
import {
	FolderGit2,
	LoaderCircle,
	RefreshCw,
} from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import {
	DialogContent,
	DialogDescription,
	DialogFooter,
	DialogHeader,
	DialogTitle,
} from "@/components/ui/dialog";
import { RestoreSparseCheckoutDialog } from "./RestoreSparseCheckoutDialog";
import { useSparseCheckoutManager } from "./useSparseCheckoutManager";

export function SparseCheckoutManagerContent({
	repositoryId,
	onBusyChange,
}: {
	onBusyChange?: (busy: boolean) => void;
	repositoryId: string;
}) {
	const controller = useSparseCheckoutManager(repositoryId);
	const editorRef = useRef<HTMLTextAreaElement>(null);
	const restoreRef = useRef<HTMLButtonElement>(null);
	const retryRef = useRef<HTMLButtonElement>(null);
	const [hasPatterns, setHasPatterns] = useState(false);
	const [coneMode, setConeMode] = useState(true);
	const [confirmDisable, setConfirmDisable] = useState(false);
	const { state, load, error, failure, clearFailure } = controller;
	const stateDraft = state?.patternText ?? "";
	const busy = controller.busyAction !== null;
	useEffect(() => {
		void load();
	}, [load]);
	useLayoutEffect(() => {
		onBusyChange?.(busy);
		return () => onBusyChange?.(false);
	}, [busy, onBusyChange]);
	useEffect(() => {
		if (!state) {
			setConfirmDisable(false);
			return;
		}
		if (editorRef.current) editorRef.current.value = stateDraft;
		setHasPatterns(state.patternCount > 0);
		setConeMode(state.enabled ? state.coneMode : true);
	}, [state, stateDraft]);

	useEffect(() => {
		if (error) retryRef.current?.focus();
		else if (failure && !confirmDisable) editorRef.current?.focus();
	}, [failure, confirmDisable, error]);
	return (
		<>
			<DialogContent
				showCloseButton={!busy}
				className="flex max-h-[88dvh] min-w-0 flex-col gap-3 overflow-y-auto motion-reduce:animate-none sm:max-w-2xl"
			>
				<DialogHeader>
					<DialogTitle className="flex items-center gap-2">
						<FolderGit2 aria-hidden="true" className="size-5 text-primary" />
						Sparse checkout
					</DialogTitle>
					<DialogDescription>
						Keep only the directories you work on in large repositories. Git
						retains the complete history and object database.
					</DialogDescription>
				</DialogHeader>
				{error ? (
					<div className="flex flex-wrap items-center gap-3 rounded-lg border bg-card p-3 text-sm">
						<span
							role="alert"
							className="min-w-0 flex-1 [overflow-wrap:anywhere]"
						>
							{error}
						</span>
						<Button
							ref={retryRef}
							onClick={() => void load()}
							size="sm"
							variant="outline"
						>
							<RefreshCw aria-hidden="true" /> Retry
						</Button>
					</div>
				) : !state || controller.isLoading ? (
					<p role="status">Reading sparse checkout…</p>
				) : (
					<>
						<div className="grid min-w-0 gap-3">
							<div className="rounded-lg border bg-card p-3">
								<p className="font-medium text-sm">
									{state.enabled
										? "Sparse working tree active"
										: "Full working tree active"}
								</p>
								<p className="mt-1 text-muted-foreground text-xs">
									{state.enabled
										? `${state.patternCount} selection${state.patternCount === 1 ? "" : "s"} checked out`
										: "No sparse rules are active."}
								</p>
							</div>
							<div className="grid gap-2">
								<label
									className="font-medium text-sm"
									htmlFor="sparse-checkout-patterns"
								>
									{coneMode ? "Directories" : "Git ignore-style patterns"}
								</label>
								<textarea
									aria-describedby="sparse-help"
									className="custom-scrollbar min-h-36 resize-y rounded-md border border-input bg-background px-3 py-2 font-mono text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring"
									defaultValue={stateDraft}
									disabled={busy}
									id="sparse-checkout-patterns"
									onInput={(event) => {
										if (failure) clearFailure();
										setHasPatterns(hasNonWhitespace(event.currentTarget.value));
									}}
									placeholder={
										coneMode ? "src\ndocs\napps/desktop" : "/*\n!/vendor/"
									}
									ref={editorRef}
								/>
								<p id="sparse-help" className="text-muted-foreground text-xs">
									{coneMode
										? "One repository-relative directory per line. Git also keeps files at the root and in parent directories."
										: "One pattern per line. Use forward slashes. Later rules can override earlier ones."}
								</p>
							</div>
							<div className="flex items-center justify-between gap-4 rounded-lg border bg-muted/35 p-3">
								<div className="min-w-0">
									<label
										className="font-medium text-sm"
										htmlFor="sparse-cone-mode"
									>
										Cone mode
									</label>
									<p className="mt-1 text-muted-foreground text-xs">
										Faster directory-based matching, recommended for monorepos.
									</p>
								</div>
								<div className="flex shrink-0 items-center gap-2">
									<span className="w-5 text-right font-medium text-muted-foreground text-xs">
										{coneMode ? "On" : "Off"}
									</span>
									<LovelySwitch
										checked={coneMode}
										disabled={busy}
										id="sparse-cone-mode"
										onCheckedChange={(checked) => {
											clearFailure();
											setConeMode(checked);
										}}
									/>
								</div>
							</div>
						</div>
						{failure && !confirmDisable && (
							<p
								role="alert"
								className="rounded-md border bg-card p-3 text-sm [overflow-wrap:anywhere]"
							>
								{failure}
							</p>
						)}
						{controller.busyAction === "Set" && (
							<p role="status">Applying selection…</p>
						)}
						<DialogFooter className="justify-between sm:justify-between">
							<Button
								ref={restoreRef}
								disabled={!state.enabled || busy}
								onClick={() => {
									clearFailure();
									setConfirmDisable(true);
								}}
								variant="outline"
							>
								Restore full checkout
							</Button>
							<Button
								disabled={!hasPatterns || busy}
								onClick={() => {
									const patternText = editorRef.current?.value ?? "";
									if (hasNonWhitespace(patternText))
										void controller.run("Set", coneMode, patternText);
								}}
							>
								{controller.busyAction === "Set" ? (
									<LoaderCircle
										aria-hidden="true"
										className="motion-safe:animate-spin"
									/>
								) : null}
								{state.enabled ? "Apply selection" : "Enable sparse checkout"}
							</Button>
						</DialogFooter>
					</>
				)}
			</DialogContent>
			{state && confirmDisable && (
				<RestoreSparseCheckoutDialog
					finalFocus={() =>
						retryRef.current ??
						(restoreRef.current?.disabled ? editorRef.current : true)
					}
					busy={busy}
					failure={failure}
					onCancel={() => {
						clearFailure();
						setConfirmDisable(false);
					}}
					onConfirm={async () => {
						if (await controller.run("Disable", false, ""))
							setConfirmDisable(false);
					}}
				/>
			)}
		</>
	);
}

function hasNonWhitespace(value: string) {
	for (let index = 0; index < value.length; index++) {
		if (!/\s/.test(value[index] ?? "")) return true;
	}
	return false;
}
