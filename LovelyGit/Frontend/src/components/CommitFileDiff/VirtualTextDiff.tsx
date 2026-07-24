import { useVirtualizer } from "@tanstack/react-virtual";
import {
	type KeyboardEvent,
	useEffect,
	useMemo,
	useRef,
	useState,
} from "react";
import type { CommitFileDiffResponse } from "@/generated/types";
import { DiffHorizontalScroller } from "./DiffHorizontalScroller";
import { estimateCodeWidth } from "./DiffLineViewport";
import {
	VirtualTextHeaders,
	VirtualTextLoading,
	VirtualTextRow,
} from "./VirtualTextRows";
import { loadVirtualText } from "./virtualTextPayload";

const OVERSCAN = 12;
const LINE_HEIGHT = 18;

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
			setScrollTop(viewport, viewport.scrollTop + LINE_HEIGHT);
			break;
		case "ArrowUp":
			setScrollTop(viewport, viewport.scrollTop - LINE_HEIGHT);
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

export function VirtualTextDiff({
	diff,
	wrapLines,
}: {
	diff: CommitFileDiffResponse;
	wrapLines: boolean;
}) {
	const [text, setText] = useState(diff.virtualText ?? "");
	const [error, setError] = useState<string | null>(null);
	const changeType = diff.virtualChangeType || "Inserted";
	useEffect(() => {
		let active = true;
		setText(diff.virtualText ?? "");
		setError(null);
		if (diff.virtualText) {
			return;
		}

		loadVirtualText(diff)
			.then((loadedText) => {
				if (active) {
					setText(loadedText);
				}
			})
			.catch((loadError: unknown) => {
				if (active) {
					setError(
						loadError instanceof Error
							? loadError.message
							: "Failed to load virtual diff text.",
					);
				}
			});

		return () => {
			active = false;
		};
	}, [diff]);
	const lineStarts = useMemo(() => buildLineStarts(text), [text]);
	const lineCount = countLines(text, lineStarts);
	const contentWidth = useMemo(
		() => estimateCodeWidth(iterVisibleWidthLines(text, lineStarts)),
		[text, lineStarts],
	);
	const viewportRef = useRef<HTMLElement | null>(null);
	const [scrollLeft, setScrollLeft] = useState(0);
	const virtualizer = useVirtualizer({
		count: lineCount,
		estimateSize: () => LINE_HEIGHT,
		getScrollElement: () => viewportRef.current,
		measureElement: (element) => element.getBoundingClientRect().height,
		overscan: OVERSCAN,
	});
	const virtualItems = virtualizer.getVirtualItems();

	if (error) {
		return (
			<div className="m-4 rounded-md border border-destructive/40 bg-destructive/10 p-3 text-sm text-destructive">
				{error}
			</div>
		);
	}

	if (!text) {
		return <VirtualTextLoading />;
	}

	return (
		<div className="flex h-full min-w-0 flex-col font-mono text-[12px] leading-[18px] text-foreground">
			<VirtualTextHeaders viewMode={diff.viewMode} />
			<section
				aria-keyshortcuts="ArrowDown ArrowUp PageDown PageUp Home End"
				aria-label="Large text diff keyboard navigation"
				className="custom-scrollbar relative min-h-0 flex-1 overflow-x-hidden overflow-y-auto outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-ring/50"
				data-virtual-text-diff-viewport
				onKeyDown={handleKeyDown}
				ref={viewportRef}
				// biome-ignore lint/a11y/noRedundantRoles: WebView2 exposes this named section as generic without the explicit role.
				role="region"
				// biome-ignore lint/a11y/noNoninteractiveTabindex: keyboard users must be able to scroll very large virtualized diffs.
				tabIndex={0}
			>
				<div
					className="relative w-full"
					style={{ height: `${virtualizer.getTotalSize()}px` }}
				>
					{virtualItems.map((item) => (
						<VirtualTextRow
							changeType={changeType}
							index={item.index}
							key={item.key}
							line={readLine(text, lineStarts, item.index)}
							measureElement={virtualizer.measureElement}
							scrollLeft={scrollLeft}
							viewMode={diff.viewMode}
							wrapLines={wrapLines}
							y={item.start}
						/>
					))}
				</div>
			</section>
			{wrapLines ? null : (
				<DiffHorizontalScroller
					contentWidth={contentWidth}
					label="Horizontal text diff scroll"
					onValueChange={setScrollLeft}
					value={scrollLeft}
				/>
			)}
		</div>
	);
}

function buildLineStarts(text: string) {
	const starts = [0];
	for (let index = 0; index < text.length; index++) {
		if (text.charCodeAt(index) === 10) {
			starts.push(index + 1);
		}
	}

	return starts;
}

function countLines(text: string, lineStarts: number[]) {
	if (text.length === 0) return 0;
	return lineStarts.length - (text.charCodeAt(text.length - 1) === 10 ? 1 : 0);
}

function readLine(text: string, starts: number[], index: number) {
	const start = starts[index] ?? text.length;
	const nextStart = starts[index + 1] ?? text.length + 1;
	const end = Math.max(start, nextStart - 1);
	return text.slice(start, text.charCodeAt(end - 1) === 13 ? end - 1 : end);
}

function* iterVisibleWidthLines(text: string, starts: number[]) {
	const sampleCount = Math.min(starts.length, 1_000);
	for (let index = 0; index < sampleCount; index++) {
		yield readLine(text, starts, index);
	}
}
