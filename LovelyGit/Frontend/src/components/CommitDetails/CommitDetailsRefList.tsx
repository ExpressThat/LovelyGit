import { useVirtualizer } from "@tanstack/react-virtual";
import type { KeyboardEvent } from "react";
import { useRef } from "react";
import type { RepositoryRefItem } from "@/generated/types";
import { CommitDetailsRefPill } from "./CommitDetailsRefPill";

const ROW_HEIGHT = 28;
const MAX_HEIGHT = 252;
const INITIAL_WINDOW = 10;

function setScrollTop(viewport: HTMLElement, nextScrollTop: number) {
	const maxScrollTop = viewport.scrollHeight - viewport.clientHeight;
	viewport.scrollTop = Math.max(0, Math.min(nextScrollTop, maxScrollTop));
}

function handleKeyDown(event: KeyboardEvent<HTMLElement>) {
	if (
		event.target !== event.currentTarget ||
		event.altKey ||
		event.ctrlKey ||
		event.metaKey ||
		event.shiftKey
	)
		return;

	const viewport = event.currentTarget;
	switch (event.key) {
		case "ArrowDown":
			setScrollTop(viewport, viewport.scrollTop + ROW_HEIGHT);
			break;
		case "ArrowUp":
			setScrollTop(viewport, viewport.scrollTop - ROW_HEIGHT);
			break;
		case "PageDown":
			setScrollTop(viewport, viewport.scrollTop + viewport.clientHeight);
			break;
		case "PageUp":
			setScrollTop(viewport, viewport.scrollTop - viewport.clientHeight);
			break;
		case "Home":
			setScrollTop(viewport, 0);
			break;
		case "End":
			setScrollTop(viewport, viewport.scrollHeight);
			break;
		default:
			return;
	}

	event.preventDefault();
}

export function CommitDetailsRefList({ refs }: { refs: RepositoryRefItem[] }) {
	const scrollRef = useRef<HTMLElement>(null);
	const virtualizer = useVirtualizer({
		count: refs.length,
		estimateSize: () => ROW_HEIGHT,
		getScrollElement: () => scrollRef.current,
		overscan: 5,
	});
	const measuredRows = virtualizer.getVirtualItems();
	const visibleRows =
		measuredRows.length > 0
			? measuredRows
			: Array.from(
					{ length: Math.min(refs.length, INITIAL_WINDOW) },
					(_, index) => ({ index, start: index * ROW_HEIGHT }),
				);

	return (
		<section
			aria-keyshortcuts="ArrowDown ArrowUp PageDown PageUp Home End"
			aria-label="All references keyboard navigation"
			className="custom-scrollbar overflow-y-auto rounded-md border bg-background p-1 outline-none focus-visible:border-ring focus-visible:ring-2 focus-visible:ring-ring/50"
			data-commit-details-ref-list="virtual"
			onKeyDown={handleKeyDown}
			ref={scrollRef}
			// biome-ignore lint/a11y/noRedundantRoles: WebView2 exposes this named section as generic without the explicit role.
			role="region"
			style={{ height: Math.min(MAX_HEIGHT, refs.length * ROW_HEIGHT + 8) }}
			// biome-ignore lint/a11y/noNoninteractiveTabindex: keyboard users must be able to scroll the virtualized reference collection.
			tabIndex={0}
		>
			<ul
				aria-label="All references"
				className="relative list-none p-0"
				// biome-ignore lint/a11y/noRedundantRoles: Tailwind list-none removes these native semantics in WebView2.
				role="list"
				style={{ height: virtualizer.getTotalSize() }}
			>
				{visibleRows.map((row) => {
					const ref = refs[row.index];
					return ref ? (
						<li
							aria-posinset={row.index + 1}
							aria-setsize={refs.length}
							className="absolute inset-x-0 flex h-7 items-center px-1"
							key={`${ref.kind}:${ref.name}`}
							// biome-ignore lint/a11y/noRedundantRoles: preserve virtual list semantics in WebView2.
							role="listitem"
							style={{ transform: `translateY(${row.start}px)` }}
						>
							<CommitDetailsRefPill refItem={ref} wide />
						</li>
					) : null;
				})}
			</ul>
		</section>
	);
}
