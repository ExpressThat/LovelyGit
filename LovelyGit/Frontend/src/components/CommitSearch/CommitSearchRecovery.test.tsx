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
	useCommitSearchRefs: () => ({
		isLoading: false,
		loadFailed: false,
		refs: [],
	}),
}));

const send = vi.mocked(sendRequestWithResponse);
const cancel = vi.mocked(sendRequestWithoutResponse);
const pendingSearch = () => deferred<ReturnType<typeof searchResponse>>();
const update = (field: HTMLElement, value: string) =>
	fireEvent.input(field, { target: { value } });

function start() {
	const onSelectCommit = vi.fn();
	const props = { open: true, onOpenChange: vi.fn(), onSelectCommit };
	const view = render(<CommitSearchDialog {...props} repositoryId="first" />);
	const input = screen.getByLabelText("Search commit history");
	const enter = () => fireEvent.keyDown(input, { key: "Enter" });
	const query = (value: string) => update(input, value);
	const changeTab = () =>
		view.rerender(<CommitSearchDialog {...props} repositoryId="second" />);
	return { input, query, changeTab, enter, onSelectCommit };
}

describe("Commit search recovery", () => {
	beforeEach(() => vi.resetAllMocks());

	it.each([
		true,
		false,
	])("distinguishes incomplete history when readable results exist (%s)", async (hasMatches) => {
		send
			.mockResolvedValueOnce({
				...searchResponse(hasMatches ? [searchResult()] : []),
				unreadableTipCount: 1,
			})
			.mockResolvedValueOnce(searchResponse());
		const dialog = start();
		dialog.query("needle");
		expect(await screen.findByRole("alert")).toHaveTextContent(
			"Some history is unavailable",
		);
		expect(screen.queryByText(/No commits match “needle”/)).toBeNull();
		expect(
			Boolean(screen.queryByRole("button", { name: /Needle result/ })),
		).toBe(hasMatches);
		fireEvent.click(screen.getByRole("button", { name: "Retry search" }));
		expect(dialog.input).toHaveFocus();
		expect(screen.queryByRole("alert")).toBeNull();
		await screen.findByRole("button", { name: /Needle result/ });
		dialog.enter();
		expect(dialog.onSelectCommit).toHaveBeenCalledExactlyOnceWith(
			searchResult().hash,
		);
	});

	it("does not start a scan for invalid dates, incomplete scopes or short text with a valid author", async () => {
		const dialog = start();
		fireEvent.click(screen.getByLabelText("Advanced commit filters"));
		update(screen.getByLabelText("Filter by author"), "Ross");
		const from = screen.getByLabelText("From commit date");
		update(from, "1968-01-01");
		expect(screen.getByText(/on or after January 1, 1970/)).toBeVisible();
		update(from, "2025-05-10");
		update(screen.getByLabelText("Until commit date"), "2025-05-09");
		expect(screen.getByText(/end date on or after/)).toBeVisible();
		update(from, "");
		const scope = screen.getByLabelText("Limit search to branch or tag");
		update(scope, "mai");
		expect(screen.getByText(/Choose a branch or tag/)).toBeVisible();
		dialog.query("n");
		update(scope, "");
		expect(screen.getByText("Enter at least 2 characters.")).toBeVisible();
		expect(send).not.toHaveBeenCalled();
		expect(cancel).not.toHaveBeenCalled();
	});

	it.each([
		"clear",
		"replace",
		"switch",
	])("releases an outstanding scan on %s and ignores its late failure", async (action) => {
		const pending = pendingSearch();
		send
			.mockReturnValueOnce(pending.promise)
			.mockResolvedValueOnce(searchResponse());
		const dialog = start();
		dialog.query("needle");
		await waitFor(() => expect(send).toHaveBeenCalledOnce());
		if (action === "switch") dialog.changeTab();
		else dialog.query(action === "clear" ? "" : "next");
		expect(cancel).toHaveBeenCalledExactlyOnceWith({
			arguments: { knownRepositoryId: "first" },
			commandType: "CancelCommitSearch",
		});
		if (action === "clear") {
			expect(screen.getByText("Find any reachable commit.")).toBeVisible();
			dialog.query("needle");
		}
		await screen.findByRole("button", { name: /Needle result/ });
		await act(async () => pending.reject(new Error("Late failure")));
		expect(screen.queryByRole("alert")).toBeNull();
		expect(cancel).toHaveBeenCalledOnce();
		dialog.enter();
		expect(dialog.onSelectCommit).toHaveBeenCalledExactlyOnceWith(
			searchResult().hash,
		);
	});

	it("stops a deep scan and resumes the same filters after a late result", async () => {
		const pending = pendingSearch();
		send
			.mockResolvedValueOnce({ ...searchResponse(), isPartial: true })
			.mockReturnValueOnce(pending.promise)
			.mockResolvedValueOnce(
				searchResponse([searchResult({ subject: "Fresh result" })]),
			);
		const dialog = start();
		dialog.query("needle");
		fireEvent.click(screen.getByLabelText("Advanced commit filters"));
		update(screen.getByLabelText("Filter by author"), "Ross");
		fireEvent.click(
			await screen.findByRole("button", { name: "Search deeper" }),
		);
		await waitFor(() => expect(send).toHaveBeenCalledTimes(2));
		expect(cancel).not.toHaveBeenCalled();
		fireEvent.click(screen.getByRole("button", { name: "Stop search" }));
		expect(dialog.input).toHaveFocus();
		expect(cancel).toHaveBeenCalledOnce();
		await act(async () => pending.resolve(searchResponse()));
		expect(screen.getByText("Search stopped.")).toBeVisible();
		dialog.enter();
		expect(dialog.onSelectCommit).not.toHaveBeenCalled();
		fireEvent.click(screen.getByRole("button", { name: "Retry search" }));
		expect(dialog.input).toHaveFocus();
		expect(screen.queryByText("Search stopped.")).toBeNull();
		await screen.findByRole("button", { name: /Fresh result/ });
		expect(send.mock.calls[2]).toEqual(send.mock.calls[1]);
		expect(send.mock.calls[2][0].arguments).toMatchObject({
			author: "Ross",
			deep: true,
			query: "needle",
		});
	});

	it("retries a failed lookup without changing the query or publishing old matches", async () => {
		send
			.mockRejectedValueOnce(new Error("Drive disconnected"))
			.mockResolvedValueOnce(searchResponse());
		const dialog = start();
		dialog.query("needle");
		expect(await screen.findByRole("alert")).toHaveTextContent(
			"Drive disconnected",
		);
		dialog.enter();
		expect(dialog.onSelectCommit).not.toHaveBeenCalled();
		fireEvent.click(screen.getByRole("button", { name: "Retry search" }));
		expect(screen.queryByRole("alert")).toBeNull();
		expect(dialog.input).toHaveValue("needle");
		expect(dialog.input).toHaveFocus();
		expect(screen.queryByRole("button", { name: "Retry search" })).toBeNull();
		await screen.findByRole("button", { name: /Needle result/ });
		expect(send.mock.calls[1]).toEqual(send.mock.calls[0]);
	});

	it("rejects short text even with a filter and releases the partial history", async () => {
		send
			.mockResolvedValueOnce({ ...searchResponse(), isPartial: true })
			.mockResolvedValueOnce(searchResponse([]));
		const dialog = start();
		fireEvent.click(screen.getByLabelText("Advanced commit filters"));
		const author = screen.getByLabelText("Filter by author");
		update(author, "R");
		expect(
			screen.getByText(/at least 2 characters for the author/),
		).toBeVisible();
		update(author, "Ross");
		await screen.findByRole("button", { name: "Search deeper" });
		dialog.query(" x ");
		expect(screen.getByText("Enter at least 2 characters.")).toBeVisible();
		expect(cancel).toHaveBeenCalledOnce();
		dialog.enter();
		expect(dialog.onSelectCommit).not.toHaveBeenCalled();
		dialog.query("");
		expect(
			await screen.findByText("No commits match these filters."),
		).toBeVisible();
		expect(send).toHaveBeenCalledTimes(2);
	});
});
