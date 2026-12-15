import { useLayoutEffect, useRef, useState } from "react";
import { Plus } from "@/components/icons/lovelyIcons";
import type { CommitDraft } from "@/lib/commitDrafts";
import {
	AnimatePresence,
	LayoutGroup,
	motion,
	useReducedMotion,
} from "@/lib/motion";
import { useRepositoryContext } from "@/lib/repositoryContext";
import { cn } from "@/lib/utils";
import { RepositoryTab } from "./RepositoryTab";
import { VirtualRepositoryTabs } from "./VirtualRepositoryTabs";

const VIRTUAL_TAB_THRESHOLD = 30;

export function Tabs() {
	const {
		closeRepository,
		currentRepositoryId,
		isLoadingRepositories,
		repositories,
		setCurrentRepositoryId,
	} = useRepositoryContext();
	const strip = useRef<HTMLDivElement>(null);
	const addTab = useRef<HTMLButtonElement>(null);
	const [error, setError] = useState<string | null>(null);
	const [closed, setClosed] = useState<string | null>(null);
	const reduced = useReducedMotion();
	const showNewTab = currentRepositoryId === null;
	const virtualizeTabs = repositories.length > VIRTUAL_TAB_THRESHOLD;

	const closeRepoTab = async (
		repositoryId: string,
		confirmed?: CommitDraft,
	) => {
		const fallbackId = repositories.find(
			(item) => item.id !== repositoryId,
		)?.id;
		await closeRepository(repositoryId, confirmed, fallbackId);
		setClosed(repositoryId);
	};

	useLayoutEffect(() => {
		if (!closed || repositories.some((item) => item.id === closed)) return;
		setClosed(null);
		const active = document.activeElement;
		if (
			active &&
			active !== document.body &&
			active.isConnected &&
			!active.closest("[role=alertdialog]")
		)
			return;
		const selected = strip.current?.querySelector<HTMLButtonElement>(
			"[aria-current=page]",
		);
		(selected ?? addTab.current)?.focus();
	}, [closed, repositories]);

	return (
		<>
			<div
				ref={strip}
				className="flex h-9 items-end border-b border-border bg-muted/30 px-2 pt-1"
			>
				<LayoutGroup id="top-nav-tabs">
					{virtualizeTabs ? (
						<VirtualRepositoryTabs
							currentRepositoryId={currentRepositoryId}
							renderTab={renderRepositoryTab}
							repositories={repositories}
						/>
					) : (
						<div className="tab-scrollbar flex min-w-0 flex-1 items-end gap-0.5 overflow-x-auto overflow-y-hidden">
							<AnimatePresence initial={false}>
								{repositories.map(renderRepositoryTab)}
								{showNewTab ? <NewTabPill key="new-tab-pill" /> : null}
							</AnimatePresence>
						</div>
					)}
					{virtualizeTabs && showNewTab ? <NewTabPill /> : null}
					<motion.button
						layout={reduced ? false : "position"}
						key="add-tab-button"
						ref={addTab}
						type="button"
						disabled={isLoadingRepositories}
						onClick={() => void setCurrentRepositoryId(null)}
						whileHover={reduced ? undefined : { y: -1 }}
						whileTap={reduced ? undefined : { scale: 0.94 }}
						transition={{
							layout: { type: "spring", stiffness: 340, damping: 28 },
						}}
						className={cn(
							"mb-1 ml-1 inline-flex size-6 shrink-0 items-center justify-center rounded-md text-muted-foreground transition-colors",
							"hover:bg-accent hover:text-accent-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2 focus-visible:ring-offset-background",
						)}
						aria-label="Open new tab"
					>
						<Plus className="size-4" />
					</motion.button>
				</LayoutGroup>
			</div>
			{error && (
				<div className="flex items-center gap-2 border-b bg-card px-3 py-1 text-sm text-card-foreground">
					<span
						role="alert"
						className="min-w-0 flex-1 [overflow-wrap:anywhere]"
					>
						{error}
					</span>
					<button
						type="button"
						className="rounded px-2 py-1 hover:bg-accent focus-visible:outline-2"
						onClick={() => setError(null)}
					>
						Dismiss
					</button>
				</div>
			)}
		</>
	);

	function renderRepositoryTab(repository: (typeof repositories)[number]) {
		return (
			<RepositoryTab
				closeRepository={closeRepoTab}
				onError={setError}
				currentRepositoryId={currentRepositoryId}
				isLoadingRepositories={isLoadingRepositories}
				key={repository.id}
				repository={repository}
				setCurrentRepositoryId={(repositoryId) =>
					void setCurrentRepositoryId(repositoryId)
				}
			/>
		);
	}
}

function NewTabPill() {
	const reduced = useReducedMotion();
	return (
		<motion.div
			animate={{ opacity: 1, y: 0, scale: 1 }}
			className="-mb-px inline-flex h-8 shrink-0 items-center rounded-t-md border border-border border-b-background bg-background px-2.5 text-xs font-semibold text-foreground"
			initial={reduced ? false : { opacity: 0, y: 8, scale: 0.98 }}
			exit={reduced ? undefined : { opacity: 0, y: 10, scale: 0.96 }}
			layout={!reduced}
		>
			New Tab
		</motion.div>
	);
}
