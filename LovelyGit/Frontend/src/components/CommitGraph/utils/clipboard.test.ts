// @vitest-environment jsdom

import { beforeEach, describe, expect, it, vi } from "vitest";
import { toast } from "@/lib/toast";
import { copyToClipboard } from "./clipboard";

vi.mock("@/lib/toast", () => ({
	toast: { error: vi.fn(), success: vi.fn() },
}));

describe("copyToClipboard", () => {
	beforeEach(() => {
		vi.clearAllMocks();
		document.body.innerHTML = "";
		Object.defineProperty(navigator, "clipboard", {
			configurable: true,
			value: { writeText: vi.fn() },
		});
	});

	it("uses the asynchronous clipboard and reports success", async () => {
		await copyToClipboard("C:/repo", "Repository path");
		expect(navigator.clipboard.writeText).toHaveBeenCalledWith("C:/repo");
		expect(toast.success).toHaveBeenCalledWith("Repository path copied");
	});

	it("falls back to a temporary selection when WebView permission fails", async () => {
		const trigger = focusedButton();
		vi.mocked(navigator.clipboard.writeText).mockRejectedValueOnce(
			new Error("Denied"),
		);
		document.execCommand = vi.fn(() => true);
		await copyToClipboard("C:/repo", "Repository path");
		expect(document.execCommand).toHaveBeenCalledWith("copy");
		expect(document.querySelector("textarea")).toBeNull();
		expect(trigger).toHaveFocus();
		expect(toast.success).toHaveBeenCalledWith("Repository path copied");
	});

	it("surfaces failure when both clipboard paths are unavailable", async () => {
		const trigger = focusedButton();
		vi.mocked(navigator.clipboard.writeText).mockRejectedValueOnce(
			new Error("Denied"),
		);
		document.execCommand = vi.fn(() => false);
		await copyToClipboard("C:/repo", "Repository path");
		expect(trigger).toHaveFocus();
		expect(toast.error).toHaveBeenCalledWith("Could not copy repository path");
	});

	it("removes the fallback and restores focus when execCommand throws", async () => {
		const trigger = focusedButton();
		vi.mocked(navigator.clipboard.writeText).mockRejectedValueOnce(
			new Error("Denied"),
		);
		document.execCommand = vi.fn(() => {
			throw new Error("Copy failed");
		});

		await copyToClipboard("C:/repo", "Repository path");

		expect(document.querySelector("textarea")).toBeNull();
		expect(trigger).toHaveFocus();
		expect(toast.error).toHaveBeenCalledWith("Could not copy repository path");
	});
});

function focusedButton() {
	const button = document.createElement("button");
	document.body.append(button);
	button.focus();
	return button;
}
