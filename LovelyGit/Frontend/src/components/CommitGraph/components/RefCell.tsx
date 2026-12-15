import { PreviewCard } from "@base-ui/react/preview-card";
import { useState } from "react";
import type { BranchIntegrationMode } from "@/components/TopNavBar/components/BranchIntegrationDialog";
import type { CommitGraphRow } from "@/generated/types";
import { motion, useReducedMotion } from "@/lib/motion";
import type { BranchAction } from "./BranchContextMenu";
import {
	buildRefCellGroupView,
	type RefCellGroupView,
} from "./RefCellGrouping";
import { groupRefs, normalizeRefs, type RefGroup } from "./RefCellUtils";
import { RefGroupHoverList } from "./RefGroupHoverList";
import { RefGroupPill, type RefGroupPillProps } from "./RefGroupPill";
import type { TagAction } from "./TagContextMenu";

export function RefCell({
	branchMutationBusy,
	branchRemoteName,
	currentBranchName,
	onBranchAction,
	onCreateBranchFromTag,
	onIntegrateBranch,
	onTagAction,
	remotePrefixes,
	row,
	tagMutationBusy,
	tagRemoteName,
}: {
	branchMutationBusy: boolean;
	branchRemoteName: string | null;
	currentBranchName: string | null;
	onBranchAction: (action: BranchAction, branchName: string) => void;
	onCreateBranchFromTag: (tagName: string, commitHash: string) => void;
	onIntegrateBranch: (mode: BranchIntegrationMode, branchName: string) => void;
	onTagAction: (action: TagAction, tagName: string) => void;
	remotePrefixes: string[];
	row: CommitGraphRow;
	tagMutationBusy: boolean;
	tagRemoteName: string | null;
}) {
	if (row.commit.refs.length === 0) {
		return <div className="h-[17px]" />;
	}
	const refs = normalizeRefs(row.commit.refs, remotePrefixes);
	const groups = groupRefs(refs, remotePrefixes, currentBranchName);
	const groupView = buildRefCellGroupView(groups);

	if (groups.length === 0) {
		return <div className="h-[17px]" />;
	}
	const pillProps = {
		branchMutationBusy,
		branchRemoteName,
		commitHash: row.commit.hash,
		currentBranchName,
		onBranchAction,
		onCreateBranchFromTag,
		onIntegrateBranch,
		onTagAction,
		remotePrefixes,
		tagMutationBusy,
		tagRemoteName,
	};

	return (
		<div className="grid h-full min-w-0 grid-cols-[minmax(0,auto)_auto] items-center justify-start gap-1 leading-none">
			{groupView.hiddenCount > 0 ? (
				<RefGroupPreview
					groups={groups}
					groupView={groupView}
					pillProps={pillProps}
				/>
			) : (
				<RefGroupPill {...pillProps} group={groupView.visibleGroups[0]} />
			)}
		</div>
	);
}

function RefGroupPreview({
	groups,
	groupView,
	pillProps,
}: {
	groups: RefGroup[];
	groupView: RefCellGroupView;
	pillProps: Omit<RefGroupPillProps, "group">;
}) {
	const reduceMotion = useReducedMotion();
	const [contextMenuOpen, setContextMenuOpen] = useState(false);
	return (
		<>
			<PreviewCard.Root>
				<PreviewCard.Trigger
					aria-label={`Show all ${groups.length} reference groups at ${pillProps.commitHash}`}
					closeDelay={180}
					delay={100}
					onClick={(event) => {
						event.preventDefault();
						event.stopPropagation();
					}}
					render={
						<motion.div
							className="flex min-w-0 shrink-0 cursor-pointer rounded-[3px] focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
							whileHover={{ scale: reduceMotion ? 1 : 1.02 }}
						/>
					}
					role="button"
					tabIndex={0}
				>
					<RefGroupPill {...pillProps} group={groupView.visibleGroups[0]} />
				</PreviewCard.Trigger>
				<PreviewCard.Portal keepMounted={contextMenuOpen}>
					<PreviewCard.Positioner
						align="start"
						className="isolate z-50"
						side="bottom"
						sideOffset={4}
					>
						<PreviewCard.Popup
							aria-label={`Reference groups at ${pillProps.commitHash.slice(0, 7)}`}
							className="w-80 max-w-[calc(var(--available-width)-0.5rem)] origin-(--transform-origin) rounded-md border bg-popover p-1.5 text-popover-foreground shadow-xl data-open:animate-in data-open:fade-in-0 data-open:zoom-in-95 data-closed:animate-out data-closed:fade-out-0 data-closed:zoom-out-95"
						>
							<RefGroupHoverList
								{...pillProps}
								groups={groups}
								onMenuOpenChange={setContextMenuOpen}
							/>
						</PreviewCard.Popup>
					</PreviewCard.Positioner>
				</PreviewCard.Portal>
			</PreviewCard.Root>
			<HiddenRefCount count={groupView.hiddenCount} />
		</>
	);
}

function HiddenRefCount({ count }: { count: number }) {
	return (
		<span
			className="inline-flex h-[14px] shrink-0 items-center rounded-[3px] border bg-muted px-1 font-semibold text-[9px] text-muted-foreground shadow-sm"
			title={`${count} additional reference groups`}
		>
			+{count}
		</span>
	);
}
