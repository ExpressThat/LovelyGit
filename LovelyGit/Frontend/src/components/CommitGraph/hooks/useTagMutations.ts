import { useEffect, useState } from "react";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitMutationTimeoutMs } from "@/lib/gitMutationTimeout";
import { toast } from "@/lib/toast";
import type { TagAction } from "../components/TagContextMenu";

export function useTagMutations({
	onRepositoryChanged,
	remoteName,
	repositoryId,
}: {
	onRepositoryChanged: () => void;
	remoteName: string | null;
	repositoryId: string | null;
}) {
	const [busyTag, setBusyTag] = useState<string | null>(null);
	const [checkoutTag, setCheckoutTag] = useState<{
		tagName: string;
		commitHash: string;
		returnFocus?: () => HTMLElement | null;
		repositoryId: string;
	} | null>(null);
	useEffect(() => {
		if (checkoutTag && checkoutTag.repositoryId !== repositoryId)
			setCheckoutTag(null);
	}, [repositoryId, checkoutTag]);
	const [deleteTagName, setDeleteTagName] = useState<string | null>(null);
	const [deleteRemoteTagName, setDeleteRemoteTagName] = useState<string | null>(
		null,
	);

	const pushTag = async (tagName: string) => {
		if (!repositoryId || !remoteName || busyTag) return;
		setBusyTag(tagName);
		const toastId = toast.loading(`Pushing ${tagName} to ${remoteName}`);
		try {
			await sendRequestWithResponse(
				{
					arguments: { remoteName, repositoryId, tagName },
					commandType: "PushTag",
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
			toast.success(`Pushed ${tagName} to ${remoteName}`, { id: toastId });
		} catch (error) {
			toast.error(
				error instanceof Error ? error.message : "Could not push tag.",
				{ id: toastId },
			);
		} finally {
			setBusyTag(null);
		}
	};

	const deleteTag = async () => {
		if (!repositoryId || !deleteTagName || busyTag) return;
		const tagName = deleteTagName;
		setBusyTag(tagName);
		const toastId = toast.loading(`Deleting ${tagName}`);
		try {
			await sendRequestWithResponse(
				{
					arguments: { repositoryId, tagName },
					commandType: "DeleteTag",
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
			setDeleteTagName(null);
			onRepositoryChanged();
			toast.success(`Deleted local tag ${tagName}`, { id: toastId });
		} catch (error) {
			toast.error(
				error instanceof Error ? error.message : "Could not delete tag.",
				{ id: toastId },
			);
		} finally {
			setBusyTag(null);
		}
	};
	const deleteRemoteTag = async () => {
		if (!repositoryId || !remoteName || !deleteRemoteTagName || busyTag) return;
		const tagName = deleteRemoteTagName;
		setBusyTag(tagName);
		const toastId = toast.loading(`Deleting ${tagName} from ${remoteName}`);
		try {
			await sendRequestWithResponse(
				{
					arguments: { remoteName, repositoryId, tagName },
					commandType: "DeleteRemoteTag",
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
			setDeleteRemoteTagName(null);
			toast.success(`Deleted ${tagName} from ${remoteName}`, { id: toastId });
		} catch (error) {
			toast.error(
				error instanceof Error ? error.message : "Could not delete remote tag.",
				{ id: toastId },
			);
		} finally {
			setBusyTag(null);
		}
	};
	const manageTag = (action: TagAction, tagName: string) => {
		if (action === "push") void pushTag(tagName);
		else if (typeof action === "object") {
			if (repositoryId)
				setCheckoutTag({
					tagName,
					repositoryId,
					commitHash: action.commitHash,
					returnFocus: action.returnFocus,
				});
		} else if (action === "deleteRemote") setDeleteRemoteTagName(tagName);
		else setDeleteTagName(tagName);
	};

	return {
		busyTag,
		checkoutTag,
		deleteTag,
		deleteRemoteTag,
		deleteRemoteTagName,
		deleteTagName,
		manageTag,
		setCheckoutTag,
		setDeleteTagName,
		setDeleteRemoteTagName,
	};
}

export type TagMutationController = ReturnType<typeof useTagMutations>;
