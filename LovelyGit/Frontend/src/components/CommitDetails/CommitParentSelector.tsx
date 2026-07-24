import {
	type KeyboardEvent as ReactKeyboardEvent,
	useEffect,
	useRef,
} from "react";
import { motion, useReducedMotion } from "@/lib/motion";
import { shortHash } from "../CommitGraph/utils/format";

export function CommitParentSelector({
	busy,
	onChange,
	parents,
	selectedIndex,
}: {
	busy: boolean;
	onChange: (index: number) => void;
	parents: string[];
	selectedIndex: number;
}) {
	const reduceMotion = useReducedMotion();
	const buttonRefs = useRef<Array<HTMLButtonElement | null>>([]);
	useEffect(() => {
		buttonRefs.current[selectedIndex]?.scrollIntoView?.({
			block: "nearest",
			inline: "nearest",
		});
	}, [selectedIndex]);
	if (parents.length < 2) return null;
	const hasManyParents = parents.length > 4;

	const navigate = (
		event: ReactKeyboardEvent<HTMLButtonElement>,
		currentIndex: number,
	) => {
		const nextIndex = parentNavigationIndex(
			event.key,
			currentIndex,
			parents.length,
		);
		if (nextIndex === null) return;
		event.preventDefault();
		buttonRefs.current[nextIndex]?.focus();
		onChange(nextIndex);
	};

	return (
		<section className="space-y-1.5">
			<p className="font-medium text-muted-foreground text-xs">
				Compare changes against
			</p>
			<fieldset
				className="custom-scrollbar flex min-w-0 gap-1 overflow-x-auto rounded-lg border bg-card p-1"
				// biome-ignore lint/a11y/noRedundantRoles: WebView2 exposes the named fieldset as generic without this role.
				role="group"
			>
				<legend className="sr-only">Merge commit parent</legend>
				{parents.map((parent, index) => {
					const selected = selectedIndex === index;
					return (
						<motion.button
							aria-label={`Compare against parent ${index + 1}, ${shortHash(parent)}`}
							aria-pressed={selected}
							className={`relative rounded-md px-2 py-1.5 text-xs disabled:opacity-60 ${
								hasManyParents ? "w-32 shrink-0" : "min-w-0 flex-1"
							}`}
							disabled={busy}
							key={parent}
							onClick={() => onChange(index)}
							onKeyDown={(event) => navigate(event, index)}
							ref={(button) => {
								buttonRefs.current[index] = button;
							}}
							tabIndex={selected ? 0 : -1}
							title={`Compare with parent ${index + 1}: ${parent}`}
							type="button"
							whileTap={reduceMotion ? undefined : { scale: 0.98 }}
						>
							{selected ? (
								<motion.span
									className="absolute inset-0 rounded-md bg-accent ring-1 ring-ring/30"
									layoutId="commit-parent-selection"
									transition={{ duration: reduceMotion ? 0 : 0.18 }}
								/>
							) : null}
							<span className="relative block truncate">
								Parent {index + 1} · {shortHash(parent)}
							</span>
						</motion.button>
					);
				})}
			</fieldset>
		</section>
	);
}

export function parentNavigationIndex(
	key: string,
	currentIndex: number,
	parentCount: number,
) {
	if (parentCount < 2) return null;
	switch (key) {
		case "ArrowLeft":
		case "ArrowUp":
			return (currentIndex - 1 + parentCount) % parentCount;
		case "ArrowRight":
		case "ArrowDown":
			return (currentIndex + 1) % parentCount;
		case "Home":
			return 0;
		case "End":
			return parentCount - 1;
		default:
			return null;
	}
}
