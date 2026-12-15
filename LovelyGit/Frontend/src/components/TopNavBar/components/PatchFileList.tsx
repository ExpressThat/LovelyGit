import { useVirtualizer } from "@tanstack/react-virtual";
import { type CSSProperties, useRef } from "react";
import type { PatchFilePreview } from "@/generated/types";
import { gitTextForDisplay } from "@/lib/gitTextDisplay";

const INITIAL_WINDOW = 9;
const ROW_HEIGHT = 32;
const VIRTUAL_FILE_THRESHOLD = 30;

type PatchListProps = { files: PatchFilePreview[]; reverse?: boolean };

export function PatchFileList({ files, reverse }: PatchListProps) {
	if (files.length <= VIRTUAL_FILE_THRESHOLD) {
		return (
			<section
				className="custom-scrollbar max-h-64 overflow-y-auto rounded-lg border bg-background focus-visible:ring-2 focus-visible:ring-ring"
				aria-label="Changed files"
				tabIndex={files.length >= 8 ? 0 : undefined}
			>
				<ul aria-label="Patch files">
					{files.map((file) => (
						<PatchFileRow file={file} key={file.path} reverse={reverse} />
					))}
				</ul>
			</section>
		);
	}

	return <VirtualPatchFileList files={files} reverse={reverse} />;
}

function VirtualPatchFileList({ files, reverse }: PatchListProps) {
	const scrollRef = useRef<HTMLElement>(null);
	const virtualizer = useVirtualizer({
		count: files.length,
		estimateSize: () => ROW_HEIGHT,
		getScrollElement: () => scrollRef.current,
		overscan: 4,
	});
	const measuredRows = virtualizer.getVirtualItems();
	const visibleRows =
		measuredRows.length > 0
			? measuredRows
			: Array.from(
					{ length: Math.min(INITIAL_WINDOW, files.length) },
					(_, index) => ({ index, start: index * ROW_HEIGHT }),
				);

	return (
		<section
			className="custom-scrollbar h-64 overflow-y-auto rounded-lg border bg-background focus-visible:ring-2 focus-visible:ring-ring"
			aria-label="Changed files"
			// biome-ignore lint/a11y/noNoninteractiveTabindex: keyboard users need to scroll to rows outside the virtual window.
			tabIndex={0}
			ref={scrollRef}
		>
			<ul
				aria-label="Patch files"
				className="relative"
				data-patch-file-list="virtual"
				style={{ height: virtualizer.getTotalSize() }}
			>
				{visibleRows.map((row) => {
					const file = files[row.index];
					return file ? (
						<PatchFileRow
							className="absolute inset-x-0"
							file={file}
							key={`${row.index}:${file.path}`}
							reverse={reverse}
							style={{ transform: `translateY(${row.start}px)` }}
						/>
					) : null;
				})}
			</ul>
		</section>
	);
}

function PatchFileRow({
	className = "",
	file,
	reverse,
	style,
}: {
	className?: string;
	file: PatchFilePreview;
	reverse?: boolean;
	style?: CSSProperties;
}) {
	const name = gitTextForDisplay(file.path);
	return (
		<li
			className={`flex h-8 items-center gap-2 border-b px-3 last:border-b-0 ${className}`}
			data-patch-file
			style={style}
		>
			<span className="min-w-0 flex-1 truncate font-mono text-xs" title={name}>
				{name}
			</span>
			<span className="text-emerald-800 dark:text-emerald-300 text-xs">
				+{reverse ? file.deletions : file.additions}
			</span>
			<span className="text-rose-800 dark:text-rose-300 text-xs">
				−{reverse ? file.additions : file.deletions}
			</span>
		</li>
	);
}
