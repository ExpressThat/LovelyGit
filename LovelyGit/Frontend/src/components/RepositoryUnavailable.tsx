import { useState } from "react";
import { FolderGit2, RefreshCw, Unlink } from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import { motion, useReducedMotion } from "@/lib/motion";
import { useRepositoryContext } from "@/lib/repositoryContext";

export function RepositoryUnavailable({
	error,
	checking,
	retry,
}: {
	error: string;
	checking: boolean;
	retry: () => void;
}) {
	const { currentRepository, closeRepository, setCurrentRepositoryId } =
		useRepositoryContext();
	const [confirm, setConfirm] = useState(false);
	const [removing, setRemoving] = useState(false);
	const [removeError, setRemoveError] = useState<string | null>(null);
	const reduced = useReducedMotion();
	const remove = async () => {
		if (!currentRepository || removing) return;
		setRemoveError(null);
		setRemoving(true);
		try {
			await closeRepository(currentRepository.id);
		} catch (failure) {
			setRemoveError(
				failure instanceof Error
					? failure.message
					: "Couldn’t remove the saved entry.",
			);
		} finally {
			setRemoving(false);
		}
	};

	return (
		<div className="flex h-full overflow-y-auto p-4">
			<motion.section
				aria-labelledby="unavailable-title"
				className="m-auto min-w-0 w-full max-w-lg rounded-xl border bg-card p-5 text-card-foreground shadow-sm"
				initial={reduced ? false : { opacity: 0, y: 6 }}
				animate={{ opacity: 1, y: 0 }}
				transition={{ duration: 0.16 }}
			>
				<div className="flex items-center gap-3">
					<FolderGit2
						aria-hidden="true"
						className="size-6 shrink-0 text-muted-foreground"
					/>
					<h1 id="unavailable-title" className="text-lg font-semibold">
						Repository unavailable
					</h1>
				</div>
				<p role="alert" className="mt-3 text-sm">
					{error}
				</p>
				{currentRepository?.path && (
					<bdi className="mt-3 block select-text rounded-md bg-muted p-3 font-mono text-xs [overflow-wrap:anywhere]">
						{currentRepository.path}
					</bdi>
				)}
				{confirm ? (
					<>
						<p role="status" className="mt-4 text-sm">
							Remove this entry from LovelyGit? All files on disk will stay
							where they are.
						</p>
						{removeError && (
							<p role="alert" className="mt-2 text-sm text-destructive">
								{removeError}
							</p>
						)}
						<div className="mt-4 flex flex-wrap gap-2">
							<Button
								disabled={removing}
								onClick={() => setConfirm(false)}
								variant="secondary"
							>
								Cancel
							</Button>
							<Button
								disabled={removing}
								onClick={() => void remove()}
								variant="destructive"
							>
								{removing ? "Removing…" : "Remove from LovelyGit"}
							</Button>
						</div>
					</>
				) : (
					<div className="mt-5 flex flex-wrap gap-2">
						<Button disabled={checking} onClick={retry}>
							<RefreshCw
								aria-hidden="true"
								className={checking ? "motion-safe:animate-spin" : ""}
							/>
							{checking ? "Checking…" : "Try again"}
						</Button>
						<Button
							onClick={() => void setCurrentRepositoryId(null)}
							variant="secondary"
						>
							Open another repository
						</Button>
						{currentRepository && (
							<Button
								onClick={() => {
									setRemoveError(null);
									setConfirm(true);
								}}
								variant="ghost"
							>
								<Unlink aria-hidden="true" /> Remove entry
							</Button>
						)}
					</div>
				)}
			</motion.section>
		</div>
	);
}
