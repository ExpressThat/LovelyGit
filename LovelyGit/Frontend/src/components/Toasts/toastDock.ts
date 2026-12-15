import { useLayoutEffect, useRef, useSyncExternalStore } from "react";

// The desktop window has one details panel and one notification stack.
let target: HTMLDivElement | null = null;
const listeners = new Set<() => void>();

function publish(next: HTMLDivElement | null) {
	if (target === next) return;
	target = next;
	for (const notify of listeners) notify();
}

function subscribe(notify: () => void) {
	listeners.add(notify);
	return () => {
		listeners.delete(notify);
	};
}

export function useToastDock() {
	return useSyncExternalStore(
		subscribe,
		() => target,
		() => null,
	);
}

export function useWorkingChangesDock(
	active: boolean,
	coveredOnCompact: boolean,
) {
	const ref = useRef<HTMLDivElement>(null);
	useLayoutEffect(() => {
		const node = ref.current;
		if (!active || !node) return;
		function release() {
			if (target === node) publish(null);
		}
		function update() {
			if (
				coveredOnCompact &&
				window.matchMedia?.("(max-width: 1000px)").matches
			)
				release();
			else publish(node);
		}
		update();
		if (!coveredOnCompact) return release;
		// Emulated media can expose matches without a working MediaQueryList event target.
		window.addEventListener("resize", update);
		return () => {
			window.removeEventListener("resize", update);
			release();
		};
	}, [active, coveredOnCompact]);
	return ref;
}
