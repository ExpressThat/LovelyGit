// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { preloadFileBlameDialog } from "@/lib/fileBlameDialogLoader";
import { FileHistoryContextMenu } from "./FileHistoryContextMenu";

vi.mock("@/lib/fileBlameDialogLoader", () => ({
	preloadFileBlameDialog: vi.fn(),
}));

describe("FileHistoryContextMenu", () => {
	it("composes directly with a file button and opens history", async () => {
		const user = userEvent.setup();
		const onOpen = vi.fn();
		const onOpenBlame = vi.fn();
		render(
			<FileHistoryContextMenu
				onOpen={onOpen}
				onOpenBlame={onOpenBlame}
				path="src/file.ts"
			>
				<button type="button">src/file.ts</button>
			</FileHistoryContextMenu>,
		);

		await user.hover(screen.getByRole("button", { name: "src/file.ts" }));
		expect(preloadFileBlameDialog).toHaveBeenCalled();
		vi.mocked(preloadFileBlameDialog).mockClear();
		await user.pointer({
			keys: "[MouseRight]",
			target: screen.getByRole("button", { name: "src/file.ts" }),
		});
		expect(
			await screen.findByRole("menuitem", { name: "View line blame" }),
		).toBeVisible();
		expect(preloadFileBlameDialog).toHaveBeenCalled();
		await user.click(
			await screen.findByRole("menuitem", { name: "View file history" }),
		);

		expect(onOpen).toHaveBeenCalledOnce();
	});

	it("offers shared and local ignore actions when supplied", async () => {
		const user = userEvent.setup();
		const onIgnoreLocal = vi.fn();
		const onIgnoreShared = vi.fn();
		render(
			<FileHistoryContextMenu
				onIgnoreLocal={onIgnoreLocal}
				onIgnoreShared={onIgnoreShared}
				onOpen={vi.fn()}
				onOpenBlame={vi.fn()}
				path="build/output.log"
			>
				<button type="button">build/output.log</button>
			</FileHistoryContextMenu>,
		);

		await user.pointer({
			keys: "[MouseRight]",
			target: screen.getByRole("button", { name: "build/output.log" }),
		});
		await user.click(
			await screen.findByRole("menuitem", {
				name: "Add exact path to .gitignore",
			}),
		);

		expect(onIgnoreShared).toHaveBeenCalledOnce();
		expect(onIgnoreLocal).not.toHaveBeenCalled();
	});

	it.each([
		{ key: "F10", shiftKey: true },
		{ key: "ContextMenu", shiftKey: false },
	])("opens from $key and focuses the first file action", async (keyPress) => {
		const user = userEvent.setup();
		render(
			<FileHistoryContextMenu
				enableKeyboardTrigger
				onOpen={vi.fn()}
				onOpenBlame={vi.fn()}
				path="src/keyboard-file.ts"
			>
				<button type="button">src/keyboard-file.ts</button>
			</FileHistoryContextMenu>,
		);
		const trigger = screen.getByRole("button", {
			name: "src/keyboard-file.ts",
		});
		trigger.focus();

		await user.keyboard(
			keyPress.shiftKey ? "{Shift>}{F10}{/Shift}" : "{ContextMenu}",
		);

		expect(
			await screen.findByRole("menu", {
				name: "Actions for src/keyboard-file.ts",
			}),
		).toBeVisible();
		expect(
			screen.getByRole("menuitem", { name: "View file history" }),
		).toHaveFocus();

		await user.keyboard("{Escape}");
		expect(trigger).toHaveFocus();
	});
});
