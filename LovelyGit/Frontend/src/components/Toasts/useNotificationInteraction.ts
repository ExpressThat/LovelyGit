import { type FocusEvent, useCallback, useLayoutEffect, useRef } from "react";
import { pauseToastExpiry, type ToastId, toast } from "@/lib/toast";

function useExpiryHold() {
	const release = useRef<(() => void) | null>(null);
	const resume = useCallback(() => {
		release.current?.();
		release.current = null;
	}, []);
	useLayoutEffect(() => resume, [resume]);
	return {
		pause() {
			release.current ??= pauseToastExpiry();
		},
		resume,
	};
}

export function useNotificationInteraction(empty: boolean) {
	const pointer = useExpiryHold();
	const keyboard = useExpiryHold();
	const previous = useRef<HTMLElement | null>(null);
	const region = useRef<HTMLElement>(null);

	// Removing a hovered notice or evicting a focused one can skip leave/blur.
	useLayoutEffect(() => {
		if (empty) pointer.resume();
		if (empty || !region.current?.contains(document.activeElement))
			keyboard.resume();
	});

	function focus(event: FocusEvent<HTMLElement>) {
		if (
			event.relatedTarget instanceof HTMLElement &&
			!event.currentTarget.contains(event.relatedTarget)
		)
			previous.current = event.relatedTarget;
		keyboard.pause();
	}

	function dismiss(id: ToastId, button: HTMLButtonElement) {
		const container = region.current;
		if (container && button === document.activeElement) {
			const buttons = Array.from(
				container.querySelectorAll<HTMLButtonElement>("[data-dismiss-toast]"),
			);
			const index = buttons.indexOf(button);
			const next = buttons[index + 1] ?? buttons[index - 1] ?? previous.current;
			if (next?.isConnected) next.focus();
			if (document.activeElement === button)
				container
					.closest("aside")
					?.querySelector<HTMLButtonElement>("[data-details-close]")
					?.focus();
			if (document.activeElement === button) button.blur();
		}
		toast.dismiss(id);
	}

	return {
		dismiss,
		regionProps: {
			ref: region,
			onFocus: focus,
			onBlur: keyboard.resume,
			onMouseEnter: pointer.pause,
			onMouseLeave: pointer.resume,
			onPointerEnter: pointer.pause,
			onPointerLeave: pointer.resume,
			onPointerCancel: pointer.resume,
		},
	};
}
