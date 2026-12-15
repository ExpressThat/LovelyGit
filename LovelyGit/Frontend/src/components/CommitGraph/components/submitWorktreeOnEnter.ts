import type { KeyboardEvent } from "react";

// Some WebView keyboard paths deliver Enter without a synthetic button click.
// Keep validation and busy guards in the form's submit handler.
export function submitWorktreeOnEnter(event: KeyboardEvent<HTMLInputElement>) {
	if (
		event.key !== "Enter" ||
		event.nativeEvent.isComposing ||
		event.defaultPrevented
	)
		return;
	event.preventDefault();
	if (!event.repeat && !event.currentTarget.disabled)
		event.currentTarget.form?.requestSubmit();
}
