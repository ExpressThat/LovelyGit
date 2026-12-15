import { useVirtualizer } from "@tanstack/react-virtual";
import { type KeyboardEvent, useLayoutEffect, useRef } from "react";
import type { KnownGitRepository } from "@/generated/types";
import type { CommitDraft } from "@/lib/commitDrafts";
import { RecentRepositoryRow } from "./RecentRepositoryRow";

const ESTIMATED_ROW_HEIGHT = 48;
const INITIAL_WINDOW = 12;
const MAX_HEIGHT = 480;

export function VirtualRecentRepositoryList({
	onOpen,
	onRemove,
	repositories,
}: {
	onOpen: (repositoryId: string) => void;
	onRemove: (repositoryId: string, confirmed?: CommitDraft) => Promise<void>;
	repositories: KnownGitRepository[];
}) {
	const scrollRef = useRef<HTMLDivElement>(null);
	const pendingFocus = useRef<{ index: number; id: string } | null>(null);
	const virtualizer = useVirtualizer({
		count: repositories.length,
		estimateSize: () => ESTIMATED_ROW_HEIGHT,
		getScrollElement: () => scrollRef.current,
		overscan: 4,
	});
	const measuredRows = virtualizer.getVirtualItems();
	const focusPendingRow = () => {
		const target = pendingFocus.current;
		if (!target) return;
		if (repositories[target.index]?.id !== target.id) {
			pendingFocus.current = null;
			return;
		}
		const row = scrollRef.current?.querySelector<HTMLButtonElement>(
			`[data-index="${target.index}"] [data-repository-row]`,
		);
		if (row) {
			pendingFocus.current = null;
			row.focus();
		}
	};
	useLayoutEffect(focusPendingRow);

	const navigate = (event: KeyboardEvent<HTMLUListElement>) => {
		if (
			event.defaultPrevented ||
			event.altKey ||
			event.ctrlKey ||
			event.metaKey ||
			event.shiftKey
		)
			return;
		const button = event.target;
		if (
			!(button instanceof HTMLElement) ||
			!button.hasAttribute("data-repository-row") ||
			!event.currentTarget.contains(button)
		)
			return;
		const current = Number(
			button.closest<HTMLElement>("[data-index]")?.dataset.index,
		);
		let index: number;
		switch (event.key) {
			case "ArrowDown":
				index = current + 1;
				break;
			case "ArrowUp":
				index = current - 1;
				break;
			case "Home":
				index = 0;
				break;
			case "End":
				index = repositories.length - 1;
				break;
			default:
				return;
		}
		event.preventDefault();
		const target = repositories[index];
		if (!target || index === current) return;
		pendingFocus.current = { index, id: target.id };
		if (scrollRef.current?.clientHeight)
			virtualizer.scrollToIndex(index, { align: "auto" });
		focusPendingRow();
	};
	const visibleRows =
		measuredRows.length > 0
			? measuredRows
			: Array.from(
					{ length: Math.min(INITIAL_WINDOW, repositories.length) },
					(_, index) => ({ index, start: index * ESTIMATED_ROW_HEIGHT }),
				);

	return (
		<div
			className="custom-scrollbar overflow-y-auto"
			data-recent-repositories="virtual"
			ref={scrollRef}
			style={{
				height: Math.min(
					MAX_HEIGHT,
					repositories.length * ESTIMATED_ROW_HEIGHT,
				),
			}}
		>
			<ul
				onKeyDown={navigate}
				aria-label="Recent repositories"
				className="relative"
				style={{ height: virtualizer.getTotalSize() }}
			>
				{visibleRows.map((row) => {
					const repository = repositories[row.index];
					return repository ? (
						<li
							className="absolute inset-x-0 pb-1"
							data-index={row.index}
							aria-posinset={row.index + 1}
							aria-setsize={repositories.length}
							key={repository.id}
							ref={virtualizer.measureElement}
							style={{ transform: `translateY(${row.start}px)` }}
						>
							<RecentRepositoryRow
								onOpen={() => onOpen(repository.id)}
								onRemove={(confirmed) => onRemove(repository.id, confirmed)}
								repository={repository}
							/>
						</li>
					) : null;
				})}
			</ul>
		</div>
	);
}
