import { useEffect, useMemo, useState } from "react";
import type {
	WorkingTreeChangedFile,
	WorkingTreeChangesResponse,
} from "@/generated/types";
import { useCommitComposer } from "./useCommitComposer";
import { useDiscardReview } from "./useDiscardReview";
import { discardWorkingChanges } from "./WorkingChangesDiscardCommand";
import { ignoreWorkingTreePath } from "./WorkingChangesIgnoreCommand";
import {
	type IndexCommandType,
	runIndexCommand,
} from "./WorkingChangesPanelCommands";
import { fileKey } from "./WorkingChangesPanelParts";

export function useWorkingChangesPanelActions({
	clearOptimisticChanges,
	changes,
	isOptimisticChangesCurrent,
	onCommitSuccess,
	onRefresh,
	repositoryId,
	setOptimisticChanges,
}: {
	clearOptimisticChanges: (expected: WorkingTreeChangesResponse) => void;
	changes: WorkingTreeChangesResponse | null;
	isOptimisticChangesCurrent: (expected: WorkingTreeChangesResponse) => boolean;
	onCommitSuccess: () => Promise<void> | void;
	onRefresh: () => Promise<void> | void;
	repositoryId: string;
	setOptimisticChanges: (changes: WorkingTreeChangesResponse | null) => void;
}) {
	const [selectedKeys, setSelectedKeys] = useState<Set<string>>(
		() => new Set(),
	);
	const [actionError, setActionError] = useState<string | null>(null);
	const [isMutating, setIsMutating] = useState(false);
	const composer = useCommitComposer(
		repositoryId,
		changes,
		onCommitSuccess,
		setActionError,
		setSelectedKeys,
	);
	const { discardReview, setDiscardFiles, isCurrentRepository } =
		useDiscardReview(repositoryId);
	const fileKeys = useMemo(
		() =>
			new Set(
				[
					...(changes?.staged ?? []),
					...(changes?.unstaged ?? []),
					...(changes?.untracked ?? []),
					...(changes?.unmerged ?? []),
				].map(fileKey),
			),
		[changes],
	);

	useEffect(() => {
		setSelectedKeys((current) => {
			const next = new Set([...current].filter((key) => fileKeys.has(key)));
			return next.size === current.size ? current : next;
		});
	}, [fileKeys]);

	return {
		actionError: actionError ?? composer.commitError,
		...composer,
		discardReview,
		discardWorkingChanges: () =>
			discardReview?.review &&
			!isMutating &&
			discardWorkingChanges({
				changes,
				discardFiles: discardReview.files,
				expectedReview: discardReview.review,
				isCurrentRepository,
				onRefresh,
				repositoryId,
				setActionError,
				setDiscardFiles,
				setIsMutating,
				setOptimisticChanges,
				setSelectedKeys,
			}),
		isBusy:
			isMutating ||
			composer.isClosing ||
			composer.isCommitting ||
			composer.isLoadingAmendMessage,
		ignorePath: (path: string, target: "Local" | "Shared") =>
			ignoreWorkingTreePath({
				clearOptimisticChanges,
				changes,
				isOptimisticChangesCurrent,
				onRefresh,
				path,
				repositoryId,
				setActionError,
				setIsMutating,
				setOptimisticChanges,
				target,
			}),
		isMutating,
		runIndexCommand: (
			commandType: IndexCommandType,
			files: WorkingTreeChangedFile[],
			includeAll: boolean,
		) =>
			runIndexCommand({
				changes,
				commandType,
				files,
				includeAll,
				onRefresh,
				repositoryId,
				setActionError,
				setIsMutating,
				setOptimisticChanges,
				setSelectedKeys,
			}),
		selectedKeys,
		setDiscardFiles,
		toggleSelected: (file: WorkingTreeChangedFile) => {
			const key = fileKey(file);
			setSelectedKeys((current) => {
				const next = new Set(current);
				if (next.has(key)) {
					next.delete(key);
				} else {
					next.add(key);
				}
				return next;
			});
		},
	};
}
