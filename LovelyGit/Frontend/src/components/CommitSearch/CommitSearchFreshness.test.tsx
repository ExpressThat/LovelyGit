// @vitest-environment jsdom

import {
	act,
	fireEvent,
	render,
	screen,
	waitFor,
} from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
	sendRequestWithoutResponse,
	sendRequestWithResponse,
} from "@/lib/commands";
import { deferred } from "@/test/remoteSync";
import { CommitSearchDialog } from "./CommitSearchDialog";
import { searchResponse, searchResult } from "./CommitSearchTestData";

vi.mock("@/lib/commands", () => ({
	sendRequestWithoutResponse: vi.fn(),
	sendRequestWithResponse: vi.fn(),
}));
vi.mock("./useCommitSearchRefs", () => ({
	useCommitSearchRefs: () => ({ isLoading: false, loadFailed: true, refs: [] }),
}));

const send = vi.mocked(sendRequestWithResponse);
const first = searchResult();
const second = searchResult({ hash: "2".repeat(40), subject: "Another match" });
const nextRow = { name: /Open commit .*Another match/ };

function start() {
	const onSelectCommit = vi.fn();
	const onOpenChange = vi.fn();
	const dialog = (repositoryId: string) => (
		<CommitSearchDialog
			{...{ onOpenChange, onSelectCommit, repositoryId }}
			open
		/>
	);
	const view = render(dialog("first"));
	const input = screen.getByLabelText("Search commit history");
	const query = (value: string) =>
		fireEvent.input(input, { target: { value } });
	const enter = () => fireEvent.keyDown(input, { key: "Enter" });
	query("needle");
	return {
		input,
		query,
		enter,
		onOpenChange,
		onSelectCommit,
		switchRepo: () => view.rerender(dialog("second")),
	};
}

describe("Commit search result ownership", () => {
	beforeEach(() => vi.resetAllMocks());

	it.each([
		"query",
		"repository",
		"author",
	] as const)("disables previous results immediately on %s change", async (change) => {
		const pending = deferred<ReturnType<typeof searchResponse>>();
		send
			.mockResolvedValueOnce(searchResponse())
			.mockReturnValueOnce(pending.promise);
		const dialog = start();
		const old = await screen.findByRole("button", {
			name: /Open commit .*Needle result/,
		});
		if (change === "query") dialog.query("another");
		if (change === "repository") {
			dialog.switchRepo();
			expect(sendRequestWithoutResponse).toHaveBeenCalledWith({
				commandType: "CancelCommitSearch",
				arguments: { knownRepositoryId: "first" },
			});
		}
		if (change === "author") {
			fireEvent.click(screen.getByLabelText("Advanced commit filters"));
			fireEvent.input(screen.getByLabelText("Filter by author"), {
				target: { value: "Ross" },
			});
		}
		dialog.enter();
		expect(dialog.onSelectCommit).not.toHaveBeenCalled();
		expect(old).not.toBeInTheDocument();
		await waitFor(() => expect(send).toHaveBeenCalledTimes(2));
		expect(
			screen.getByRole("status", { name: "Searching commit history" }),
		).toBeVisible();
		dialog.enter();
		expect(dialog.onOpenChange).not.toHaveBeenCalled();
		pending.resolve(searchResponse([second]));
		await screen.findByRole("button", nextRow);
		dialog.enter();
		expect(dialog.onSelectCommit).toHaveBeenCalledExactlyOnceWith(second.hash);
		expect(dialog.onOpenChange).toHaveBeenCalledExactlyOnceWith(false);
	});

	it("ignores late errors and invalidates a failed query when retrying", async () => {
		const slow = deferred<ReturnType<typeof searchResponse>>();
		send
			.mockReturnValueOnce(slow.promise)
			.mockRejectedValueOnce(new Error("Cannot read history"))
			.mockResolvedValueOnce(searchResponse([second]));
		const dialog = start();
		await waitFor(() => expect(send).toHaveBeenCalledOnce());
		dialog.query("failed");
		expect(await screen.findByRole("alert")).toHaveTextContent(
			"Cannot read history",
		);
		dialog.enter();
		expect(dialog.onSelectCommit).not.toHaveBeenCalled();
		dialog.query("needle");
		expect(screen.queryByRole("alert")).toBeNull();
		await screen.findByRole("button", nextRow);
		await act(async () => slow.reject(new Error("Late failure")));
		expect(screen.queryByRole("alert")).toBeNull();
		dialog.enter();
		expect(dialog.onSelectCommit).toHaveBeenCalledExactlyOnceWith(second.hash);
	});

	it("leaves arrows and Enter to the input method while composing", async () => {
		send.mockResolvedValueOnce(searchResponse([first, second]));
		const dialog = start();
		await screen.findByRole("button", nextRow);
		for (const key of ["ArrowDown", "Enter"]) {
			expect(fireEvent.keyDown(dialog.input, { key, isComposing: true })).toBe(
				true,
			);
		}
		expect(dialog.onSelectCommit).not.toHaveBeenCalled();
		fireEvent.keyDown(dialog.input, { key: "ArrowDown" });
		expect(screen.getByText(/2 of 2.*Another match/)).toHaveClass("sr-only");
		dialog.enter();
		expect(dialog.onSelectCommit).toHaveBeenCalledExactlyOnceWith(second.hash);
	});

	it("keeps focus through deeper search and starts at the first quick match after clearing filters", async () => {
		send
			.mockResolvedValueOnce({ ...searchResponse(), isPartial: true })
			.mockResolvedValueOnce(searchResponse([first, second]))
			.mockResolvedValueOnce(searchResponse([first, second]));
		const dialog = start();
		fireEvent.click(screen.getByLabelText("Advanced commit filters"));
		fireEvent.input(screen.getByLabelText("Filter by author"), {
			target: { value: "Ross" },
		});
		const deeper = await screen.findByRole("button", { name: "Search deeper" });
		deeper.focus();
		fireEvent.click(deeper);
		expect(dialog.input).toHaveFocus();
		dialog.enter();
		expect(dialog.onSelectCommit).not.toHaveBeenCalled();
		await screen.findByRole("button", nextRow);
		fireEvent.keyDown(dialog.input, { key: "ArrowDown" });
		fireEvent.click(screen.getByLabelText("Clear search filters"));
		await screen.findByRole("button", nextRow);
		expect(send).toHaveBeenLastCalledWith(
			expect.objectContaining({
				arguments: expect.objectContaining({
					author: "",
					deep: false,
					limit: 50,
				}),
			}),
			undefined,
		);
		dialog.enter();
		expect(dialog.onSelectCommit).toHaveBeenCalledExactlyOnceWith(first.hash);
	});
});
