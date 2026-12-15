import { useEffect, useMemo, useRef, useState } from "react";
import { Search } from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import {
	Dialog,
	DialogContent,
	DialogDescription,
	DialogHeader,
	DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { CommandPaletteList } from "./CommandPaletteList";
import { nextEnabledItem } from "./commandPaletteItems";
import { filterPaletteItems, repositoryMode } from "./paletteSearch";
import { type PaletteOptions, usePaletteItems } from "./usePaletteItems";

export function CommandPalette(props: PaletteOptions) {
	const { open, onOpenChange } = props;
	const {
		items,
		isLoadingRepositories,
		repositoryListError,
		reloadRepositories,
	} = usePaletteItems(props);
	const [query, setQuery] = useState("");
	const [activeId, setActiveId] = useState<string | null>(null);
	const input = useRef<HTMLInputElement>(null);
	const scoped = repositoryMode(query);
	const filtered = useMemo(
		() => filterPaletteItems(items, query),
		[items, query],
	);
	const activeIndex =
		activeId === null ? 0 : filtered.findIndex((item) => item.id === activeId);
	const active = filtered[activeIndex];
	const select = (index: number) => setActiveId(filtered[index]?.id ?? null);
	const search = (value: string) => {
		setQuery(value);
		setActiveId(null);
	};
	useEffect(() => {
		if (!open) {
			setQuery("");
			setActiveId(null);
		} else if (activeId === null && active) {
			setActiveId(active.id);
		}
	}, [open, activeId, active]);

	const empty = !scoped ? (
		"No matching commands"
	) : isLoadingRepositories ? (
		"Loading repositories…"
	) : repositoryListError ? (
		<div className="grid justify-items-center gap-3">
			<span role="alert" className="[overflow-wrap:anywhere]">
				{repositoryListError}
			</span>
			<Button
				variant="secondary"
				size="sm"
				onClick={() => {
					input.current?.focus();
					void reloadRepositories().catch(() => undefined);
				}}
			>
				Try again
			</Button>
		</div>
	) : query.trimStart().slice(1).trim() ? (
		"No matching repositories"
	) : (
		"No saved repositories"
	);

	return (
		<Dialog onOpenChange={onOpenChange} open={open}>
			<DialogContent
				initialFocus={input}
				className="top-[16%] flex max-h-[calc(84%-1rem)] max-w-xl translate-y-0 flex-col gap-0 overflow-hidden p-0 sm:max-w-xl"
				showCloseButton={false}
			>
				<DialogHeader className="sr-only">
					<DialogTitle>Command palette</DialogTitle>
					<DialogDescription>
						Search actions and repositories. Start with @ for repositories only.
						Use the arrow keys and Enter to choose a result.
					</DialogDescription>
				</DialogHeader>
				<div className="flex shrink-0 items-center gap-2 border-b px-3">
					<Search
						aria-hidden="true"
						className="size-4 shrink-0 text-muted-foreground"
					/>
					<Input
						ref={input}
						aria-label="Search commands"
						className="h-12 border-0 bg-transparent px-0 text-sm shadow-none focus-visible:ring-0 dark:bg-transparent"
						onInput={(event) => search(event.currentTarget.value)}
						onKeyDown={(event) => {
							if (event.nativeEvent.isComposing) return;
							if (event.key === "ArrowDown" || event.key === "ArrowUp") {
								event.preventDefault();
								select(
									nextEnabledItem(
										filtered,
										activeIndex,
										event.key === "ArrowDown" ? 1 : -1,
									),
								);
							}
							if (event.key === "Enter") {
								event.preventDefault();
								if (active && !active.disabled) active.run();
							}
						}}
						placeholder="Type a command or repository…"
						spellCheck={false}
						value={query}
					/>
					<Button
						size="sm"
						aria-label="Repositories only"
						aria-pressed={scoped}
						title="Start with @ to search saved repositories"
						variant={scoped ? "secondary" : "ghost"}
						className="text-muted-foreground aria-pressed:text-foreground"
						onClick={() => {
							search(
								scoped ? query.trimStart().slice(1).trimStart() : `@${query}`,
							);
							input.current?.focus();
						}}
					>
						<kbd className="rounded border border-border px-1 font-mono text-xs">
							@
						</kbd>
						Repositories
					</Button>
				</div>
				<div className="flex min-h-0 flex-col p-2">
					<CommandPaletteList
						activeIndex={activeIndex}
						items={filtered}
						onActiveIndexChange={select}
						empty={empty}
					/>
				</div>
				<footer className="flex shrink-0 items-center gap-3 border-t bg-card/60 px-4 py-2 text-xs text-muted-foreground">
					<span>↑↓ Navigate</span>
					<span>↵ {scoped ? "Switch" : "Run"}</span>
					<span>Esc Close</span>
					<span
						className="ml-auto tabular-nums"
						role="status"
						aria-atomic="true"
					>
						{active ? activeIndex + 1 : 0} of {filtered.length}
						<span className="sr-only">
							{active
								? `, ${active.label}, ${active.description}${active.disabled ? ", unavailable" : ""}`
								: filtered.length
									? ", selection removed. Use arrow keys to choose another result."
									: ", no results"}
						</span>
					</span>
				</footer>
			</DialogContent>
		</Dialog>
	);
}
