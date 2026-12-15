import { useLayoutEffect, useRef } from "react";

export function useComposerFocus(
	expanded: boolean,
	onChange: (value: boolean) => void,
) {
	const toggle = useRef<HTMLButtonElement>(null);
	const collapse = useRef<HTMLButtonElement>(null);
	const title = useRef<HTMLInputElement>(null);
	const requested = useRef<boolean | null>(null);

	useLayoutEffect(() => {
		// Only transfer focus for user-initiated changes. Mounting a draft
		// must not take focus from the file list or a repository tab.
		if (requested.current !== expanded) return;
		requested.current = null;
		if (!expanded) toggle.current?.focus();
		else if (title.current?.disabled) collapse.current?.focus();
		else title.current?.focus();
	}, [expanded]);

	return {
		toggle,
		collapse,
		title,
		change: (next: boolean) => {
			requested.current = next;
			onChange(next);
		},
	};
}
