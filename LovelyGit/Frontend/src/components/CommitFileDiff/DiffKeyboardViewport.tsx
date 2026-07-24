import type { KeyboardEvent, ReactNode, RefObject } from "react";

const LINE_HEIGHT = 18;
const KEYBOARD_SHORTCUTS = "ArrowDown ArrowUp PageDown PageUp Home End";

export function DiffKeyboardViewport({
	children,
	label,
	viewportRef,
	virtualText = false,
}: {
	children: ReactNode;
	label: string;
	viewportRef: RefObject<HTMLElement | null>;
	virtualText?: boolean;
}) {
	return (
		<section
			aria-keyshortcuts={KEYBOARD_SHORTCUTS}
			aria-label={label}
			className="custom-scrollbar relative min-h-0 flex-1 overflow-x-hidden overflow-y-auto outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-ring/50"
			data-diff-scroll-viewport
			data-virtual-text-diff-viewport={virtualText || undefined}
			onKeyDown={handleKeyDown}
			ref={viewportRef}
			// biome-ignore lint/a11y/noRedundantRoles: WebView2 exposes this named section as generic without the explicit role.
			role="region"
			// biome-ignore lint/a11y/noNoninteractiveTabindex: keyboard users must be able to scroll the complete virtualized diff.
			tabIndex={0}
		>
			{children}
		</section>
	);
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

function setScrollTop(viewport: HTMLElement, nextScrollTop: number) {
	const maxScrollTop = viewport.scrollHeight - viewport.clientHeight;
	viewport.scrollTop = Math.max(0, Math.min(nextScrollTop, maxScrollTop));
}
