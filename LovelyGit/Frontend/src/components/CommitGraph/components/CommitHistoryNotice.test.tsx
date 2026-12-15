// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { createRef } from "react";
import { expect, it, vi } from "vitest";
import { CommitHistoryNotice } from "./CommitHistoryNotice";

const error = "Read interrupted";

function scenario() {
	const retry = vi.fn();
	const historyRef = createRef<HTMLElement>();
	const display = (
		message: string | null,
		isRetrying = false,
		totalRows = 3,
		isInitialLoading = false,
	) => (
		<>
			<CommitHistoryNotice
				history={{
					error: message,
					unavailableCommitHash: null,
					isRetrying,
					totalRows,
					retry,
					isInitialLoading,
				}}
				historyRef={historyRef}
			/>
			<section ref={historyRef} tabIndex={-1} aria-label="History" />
			<button type="button">Other action</button>
		</>
	);
	const { rerender } = render(display(error));
	return {
		display,
		retry,
		rerender,
		user: userEvent.setup(),
		button: screen.getByRole("button", {
			name: "Retry loading commit history",
		}),
	};
}

it("preserves keyboard access through a second failure and returns focus to history", async () => {
	const { display, retry, rerender, user, button } = scenario();
	await user.tab();
	expect(button).toHaveFocus();
	await user.keyboard("{Enter}");
	rerender(display(error, true));
	expect(screen.getByRole("status")).toHaveTextContent("Retrying");
	await user.keyboard(" ");
	expect(retry).toHaveBeenCalledOnce();
	rerender(display("Still busy"));
	expect(screen.getByRole("alert")).toHaveTextContent("Still busy");
	expect(button).toHaveFocus();
	await user.keyboard(" ");
	expect(retry).toHaveBeenCalledTimes(2);
	rerender(display(null));
	expect(screen.getByRole("region")).toHaveFocus();
	expect(screen.queryByRole("alert")).toBeNull();
});

it("does not steal focus from other controls when the retry succeeds", async () => {
	const { display, rerender, user, button } = scenario();
	await user.click(button);
	rerender(display(error, true));
	await user.tab();
	rerender(display(null));
	expect(screen.getByRole("button", { name: "Other action" })).toHaveFocus();
});

it("distinguishes loading from a valid empty history", () => {
	const { display, rerender } = scenario();
	rerender(display(null, false, 0, true));
	expect(screen.queryByRole("status")).toBeNull();
	rerender(display(null, false, 0));
	expect(screen.getByRole("status")).toHaveTextContent("No commits yet");
});

it("retries missing refs together with history and can retry refs on their own", async () => {
	const retry = vi.fn(),
		refresh = vi.fn();
	const historyRef = createRef<HTMLElement>();
	const user = userEvent.setup();
	function notice(message: string | null) {
		return (
			<CommitHistoryNotice
				history={{
					error: message,
					unavailableCommitHash: null,
					isRetrying: false,
					isInitialLoading: false,
					totalRows: 1,
					retry,
				}}
				historyRef={historyRef}
				references={{ status: "error", message: "Cannot read HEAD", refresh }}
			/>
		);
	}
	const { rerender } = render(notice(error));
	await user.click(
		screen.getByRole("button", { name: "Retry loading commit history" }),
	);
	expect(retry).toHaveBeenCalledOnce();
	expect(refresh).toHaveBeenCalledOnce();
	rerender(notice(null));
	expect(screen.getByRole("alert")).toHaveTextContent("Cannot read HEAD");
	await user.click(
		screen.getByRole("button", { name: "Retry loading repository references" }),
	);
	expect(refresh).toHaveBeenCalledTimes(2);
	expect(retry).toHaveBeenCalledOnce();
});

it.each([
	0, 2,
])("shows an unreadable object with %i visible commits instead of a false empty state", async (totalRows) => {
	const hash = "feca".repeat(16);
	const retry = vi.fn();
	const user = userEvent.setup();
	render(
		<CommitHistoryNotice
			history={{
				error: null,
				unavailableCommitHash: hash,
				isInitialLoading: false,
				isRetrying: false,
				totalRows,
				retry,
			}}
			historyRef={createRef<HTMLElement>()}
		/>,
	);
	const alert = screen.getByRole("alert");
	expect(alert).toHaveTextContent(
		totalRows ? "History is incomplete" : "Couldn’t read commit history",
	);
	expect(alert).toHaveTextContent(hash.slice(0, 12));
	expect(screen.getByTitle(hash)).toBeVisible();
	expect(screen.queryByText(/No commits yet/)).toBeNull();
	await user.click(
		screen.getByRole("button", { name: "Retry loading commit history" }),
	);
	expect(retry).toHaveBeenCalledOnce();
});
