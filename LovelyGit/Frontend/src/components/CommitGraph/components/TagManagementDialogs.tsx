import type { CommitGraphRow } from "@/generated/types";
import type { TagMutationController } from "../hooks/useTagMutations";
import {
	LazyCheckoutTagDialog,
	LazyCreateTagDialog,
	LazyDeleteRemoteTagDialog,
	LazyDeleteTagDialog,
} from "./LazyGraphManagementDialogs";

export function TagManagementDialogs({
	controller,
	existingTagNames,
	onCreateOpenChange,
	onRepositoryChanged,
	remoteName,
	repositoryId,
	tagCommit,
}: {
	controller: TagMutationController;
	existingTagNames: string[];
	onCreateOpenChange: (commit: CommitGraphRow | null) => void;
	onRepositoryChanged: () => void;
	remoteName: string | null;
	repositoryId: string | null;
	tagCommit: CommitGraphRow | null;
}) {
	const {
		busyTag,
		checkoutTag,
		deleteRemoteTag,
		deleteRemoteTagName,
		deleteTag,
		deleteTagName,
	} = controller;
	return (
		<>
			{checkoutTag && checkoutTag.repositoryId === repositoryId ? (
				<LazyCheckoutTagDialog
					key={JSON.stringify([
						repositoryId,
						checkoutTag.tagName,
						checkoutTag.commitHash,
					])}
					commitHash={checkoutTag.commitHash}
					returnFocus={checkoutTag.returnFocus}
					onClose={() => controller.setCheckoutTag(null)}
					onRepositoryChanged={onRepositoryChanged}
					repositoryId={repositoryId}
					tagName={checkoutTag.tagName}
				/>
			) : null}
			{tagCommit ? (
				<LazyCreateTagDialog
					commit={tagCommit}
					existingTagNames={existingTagNames}
					key={tagCommit.commit.hash}
					onOpenChange={onCreateOpenChange}
					onRepositoryChanged={onRepositoryChanged}
					remoteName={remoteName}
					repositoryId={repositoryId}
				/>
			) : null}
			<LazyDeleteTagDialog
				isBusy={busyTag !== null}
				onConfirm={() => void deleteTag()}
				onOpenChange={controller.setDeleteTagName}
				tagName={deleteTagName}
			/>
			<LazyDeleteRemoteTagDialog
				isBusy={busyTag !== null}
				onConfirm={() => void deleteRemoteTag()}
				onOpenChange={controller.setDeleteRemoteTagName}
				remoteName={remoteName}
				tagName={deleteRemoteTagName}
			/>
		</>
	);
}
