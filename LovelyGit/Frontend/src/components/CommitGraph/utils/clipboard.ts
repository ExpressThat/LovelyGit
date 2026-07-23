import { toast } from "@/lib/toast";

export async function copyToClipboard(value: string, label: string) {
	try {
		if (navigator.clipboard?.writeText) {
			await navigator.clipboard.writeText(value);
		} else if (!copyWithSelection(value)) {
			throw new Error("Clipboard is unavailable");
		}
		toast.success(`${label} copied`);
	} catch {
		if (copyWithSelection(value)) {
			toast.success(`${label} copied`);
		} else {
			toast.error(`Could not copy ${label.toLowerCase()}`);
		}
	}
}

function copyWithSelection(value: string) {
	const returnFocus =
		document.activeElement instanceof HTMLElement
			? document.activeElement
			: null;
	const textarea = document.createElement("textarea");
	textarea.value = value;
	textarea.setAttribute("readonly", "");
	textarea.style.position = "fixed";
	textarea.style.opacity = "0";
	document.body.append(textarea);
	try {
		textarea.select();
		return document.execCommand?.("copy") ?? false;
	} catch {
		return false;
	} finally {
		textarea.remove();
		if (returnFocus?.isConnected) {
			returnFocus.focus({ preventScroll: true });
		}
	}
}
