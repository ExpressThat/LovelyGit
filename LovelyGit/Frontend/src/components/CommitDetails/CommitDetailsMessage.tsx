import type { KeyboardEvent } from "react";
import { gitMessageForDisplay } from "@/lib/gitTextDisplay";

const lineScrollDistance = 20;

function setMessageScrollTop(message: HTMLElement, nextScrollTop: number) {
	const maxScrollTop = message.scrollHeight - message.clientHeight;
	message.scrollTop = Math.max(0, Math.min(nextScrollTop, maxScrollTop));
}

function handleMessageKeyDown(event: KeyboardEvent<HTMLElement>) {
	const message = event.currentTarget;
	if (message.scrollHeight <= message.clientHeight) return;

	switch (event.key) {
		case "ArrowDown":
			setMessageScrollTop(message, message.scrollTop + lineScrollDistance);
			break;
		case "ArrowUp":
			setMessageScrollTop(message, message.scrollTop - lineScrollDistance);
			break;
		case "PageDown":
			setMessageScrollTop(message, message.scrollTop + message.clientHeight);
			break;
		case "PageUp":
			setMessageScrollTop(message, message.scrollTop - message.clientHeight);
			break;
		case "Home":
			setMessageScrollTop(message, 0);
			break;
		case "End":
			setMessageScrollTop(message, message.scrollHeight);
			break;
		default:
			return;
	}

	event.preventDefault();
}

export function CommitDetailsMessage({ message }: { message: string }) {
	if (!message) return null;
	const displayMessage = gitMessageForDisplay(message);

	return (
		<section
			aria-label="Commit message"
			className="custom-scrollbar max-h-36 overflow-x-hidden overflow-y-auto rounded-md border bg-card p-3 text-card-foreground outline-none focus-visible:border-ring focus-visible:ring-2 focus-visible:ring-ring/50 min-[1000px]:max-h-56"
			// biome-ignore lint/a11y/noRedundantRoles: WebView2 exposes this named section as generic without the explicit role.
			role="region"
			// biome-ignore lint/a11y/noNoninteractiveTabindex: keyboard users must be able to scroll long commit messages.
			tabIndex={0}
			onKeyDown={handleMessageKeyDown}
		>
			<pre className="whitespace-pre-wrap break-words font-mono text-xs leading-5 [overflow-wrap:anywhere]">
				{displayMessage}
			</pre>
		</section>
	);
}
