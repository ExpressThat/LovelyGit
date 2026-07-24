import type { Ref } from "react";
import { X } from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import type { CommitChangedFile } from "@/generated/types";
import {
	repositoryPathForAccessibleName,
	repositoryPathForDisplay,
} from "@/lib/repositoryPathDisplay";
import { changedFileStatusLabel } from "../CommitDetails/commitChangedFilePresentation";
import { DiffToolbarControls } from "./DiffToolbarControls";

export function CommitFileDiffHeader({
	closeButtonRef,
	file,
	onClose,
	showStats = true,
	titleId,
}: {
	closeButtonRef?: Ref<HTMLButtonElement>;
	file: CommitChangedFile;
	onClose: () => void;
	showStats?: boolean;
	titleId?: string;
}) {
	const displayPath = renamedPath(file);
	const currentPath = repositoryPathForDisplay(file.path);
	const previousPath = file.oldPath
		? repositoryPathForDisplay(file.oldPath)
		: null;
	return (
		<header className="shrink-0 border-b bg-popover text-popover-foreground">
			<div className="flex h-10 items-center gap-2 px-3">
				<h2
					aria-label={renamedAccessiblePath(file)}
					className="flex min-w-0 flex-1 items-baseline font-mono text-sm text-muted-foreground"
					id={titleId}
					title={displayPath}
				>
					{previousPath ? (
						<>
							<span className="min-w-0 truncate">{previousPath}</span>
							<span className="shrink-0 px-1 text-primary">→</span>
							<span className="max-w-[55%] shrink-0 truncate font-semibold text-foreground">
								{currentPath}
							</span>
						</>
					) : (
						<>
							<span className="min-w-0 truncate">
								{folderPrefix(currentPath)}
							</span>
							<span className="max-w-[72%] shrink-0 truncate font-semibold text-foreground">
								{fileName(currentPath)}
							</span>
						</>
					)}
				</h2>
				<div className="hidden items-center gap-2 text-[10px] uppercase text-muted-foreground md:flex">
					<span>{changedFileStatusLabel(file)}</span>
					{showStats ? (
						<span>
							+{file.additions} -{file.deletions}
						</span>
					) : null}
				</div>
				<Button
					aria-label="Close diff"
					ref={closeButtonRef}
					size="icon-sm"
					onClick={onClose}
					type="button"
					variant="ghost"
				>
					<X aria-hidden="true" size={16} />
				</Button>
			</div>
			{file.isBinary ||
			file.status === "ModeChanged" ||
			file.status === "Renamed" ? null : (
				<DiffToolbarControls />
			)}
		</header>
	);
}

function renamedPath(file: CommitChangedFile) {
	const path = repositoryPathForDisplay(file.path);
	return file.oldPath
		? `${repositoryPathForDisplay(file.oldPath)} → ${path}`
		: path;
}

function renamedAccessiblePath(file: CommitChangedFile) {
	const path = repositoryPathForAccessibleName(file.path);
	return file.oldPath
		? `${repositoryPathForAccessibleName(file.oldPath)} → ${path}`
		: path;
}

function folderPrefix(path: string) {
	const slashIndex = path.lastIndexOf("/");
	return slashIndex >= 0 ? path.slice(0, slashIndex + 1) : "";
}

function fileName(path: string) {
	const slashIndex = path.lastIndexOf("/");
	return slashIndex >= 0 ? path.slice(slashIndex + 1) : path;
}
