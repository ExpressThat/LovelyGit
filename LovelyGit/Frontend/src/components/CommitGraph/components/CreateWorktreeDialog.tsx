import { useEffect, useRef, useState } from "react";
import { BranchPicker } from "@/components/BranchPicker/BranchPicker";
import {
	FolderGit2,
	FolderOpen,
	LoaderCircle,
} from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import {
	Dialog,
	DialogContent,
	DialogDescription,
	DialogFooter,
	DialogHeader,
	DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import type { RepositoryWorktreeItem } from "@/generated/types";
import { motion, useReducedMotion } from "@/lib/motion";
import { submitWorktreeOnEnter } from "./submitWorktreeOnEnter";

export function CreateWorktreeDialog({
	branchName,
	branches,
	existingWorktree,
	error,
	isBusy,
	onChooseDestination,
	onBranchChange,
	onClose,
	onCreate,
	onOpenExisting,
}: {
	branchName: string;
	branches: string[];
	existingWorktree: RepositoryWorktreeItem | null;
	error?: string | null;
	isBusy: boolean;
	onChooseDestination: () => Promise<string | null>;
	onBranchChange: (branchName: string) => void;
	onClose: () => void;
	onCreate: (path: string) => void;
	onOpenExisting: (worktree: RepositoryWorktreeItem) => void;
}) {
	const [path, setPath] = useState("");
	const [isChoosing, setIsChoosing] = useState(false);
	const reduceMotion = useReducedMotion();
	const input = useRef<HTMLInputElement>(null);
	const [pickerError, setPickerError] = useState<string | null>(null);
	const failure = pickerError ?? error;
	const disabled = isBusy || isChoosing;
	useEffect(() => {
		if (failure && !disabled) input.current?.focus();
	}, [failure, disabled]);
	const choose = async () => {
		setIsChoosing(true);
		setPickerError(null);
		try {
			const selected = await onChooseDestination();
			if (selected) setPath(selected);
		} catch (reason) {
			setPickerError(
				reason instanceof Error
					? reason.message
					: "Could not open the folder picker. Enter a path or try again.",
			);
		} finally {
			setIsChoosing(false);
		}
	};

	return (
		<Dialog open onOpenChange={(open) => !open && !isBusy && onClose()}>
			<DialogContent
				className="max-h-[90dvh] overflow-y-auto motion-reduce:animate-none"
				showCloseButton={!isBusy}
			>
				<form
					className="min-w-0"
					onSubmit={(event) => {
						event.preventDefault();
						if (disabled || existingWorktree || !branchName || !path.trim())
							return;
						setPickerError(null);
						onCreate(path.trim());
					}}
				>
					<DialogHeader>
						<DialogTitle className="flex min-w-0 items-center gap-2 pr-5 [overflow-wrap:anywhere]">
							<FolderGit2 aria-hidden="true" className="size-5 text-primary" />
							{branchName ? `Worktree for ${branchName}` : "Create worktree"}
						</DialogTitle>
						<DialogDescription>
							Check out this branch in another folder without switching your
							current workspace.
						</DialogDescription>
					</DialogHeader>
					<div className="grid gap-4 py-4">
						{!branchName ? (
							<div className="grid gap-2 text-sm">
								<span className="font-medium">Branch</span>
								<BranchPicker
									ariaLabel="Worktree branch"
									disabled={isBusy}
									onValueChange={onBranchChange}
									options={branches}
									placeholder="Choose a local branch"
									value={branchName}
								/>
							</div>
						) : null}
						{existingWorktree ? (
							<motion.div
								animate={{ y: 0 }}
								className="grid min-w-0 gap-2 rounded-lg border bg-card p-3"
								initial={{ y: reduceMotion ? 0 : -4 }}
							>
								<span className="text-muted-foreground text-sm">
									This branch is already checked out in a worktree.
								</span>
								<span
									className="font-mono text-xs [overflow-wrap:anywhere]"
									title={existingWorktree.path}
								>
									{existingWorktree.path}
								</span>
							</motion.div>
						) : branchName ? (
							<div className="grid min-w-0 gap-2 text-sm">
								<label className="font-medium" htmlFor="worktree-path">
									Worktree destination
								</label>
								<span className="flex gap-2">
									<Input
										ref={input}
										onKeyDown={submitWorktreeOnEnter}
										disabled={disabled}
										id="worktree-path"
										onChange={(event) => setPath(event.currentTarget.value)}
										onInput={(event) => setPath(event.currentTarget.value)}
										placeholder="Choose an empty folder"
										value={path}
									/>
									<Button
										aria-label="Browse for worktree destination"
										disabled={disabled}
										onClick={() => void choose()}
										type="button"
										variant="outline"
									>
										{isChoosing ? (
											<LoaderCircle className="animate-spin" />
										) : (
											<FolderOpen />
										)}
										Browse
									</Button>
								</span>
							</div>
						) : branches.length === 0 ? (
							<p className="text-sm text-muted-foreground">
								Create a local branch before adding another worktree.
							</p>
						) : null}
					</div>
					{failure && (
						<p className="mb-3 text-sm [overflow-wrap:anywhere]" role="alert">
							{failure}
						</p>
					)}
					<DialogFooter>
						<Button
							disabled={isBusy}
							onClick={onClose}
							type="button"
							variant="outline"
						>
							Cancel
						</Button>
						{existingWorktree ? (
							<Button
								disabled={isBusy || existingWorktree.isCurrent}
								onClick={() => onOpenExisting(existingWorktree)}
								type="button"
							>
								<FolderGit2 /> Open worktree
							</Button>
						) : branchName ? (
							<Button disabled={disabled || !path.trim()} type="submit">
								{isBusy ? (
									<LoaderCircle className="animate-spin" />
								) : (
									<FolderGit2 />
								)}
								{isBusy ? "Creating" : "Create worktree"}
							</Button>
						) : null}
					</DialogFooter>
				</form>
			</DialogContent>
		</Dialog>
	);
}
