// @vitest-environment jsdom
import { act, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import type { CommitFileDiffLine } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { deferred } from "@/test/remoteSync";
import { addition, diff, file } from "@/test/workingDiff";
import * as compact from "../CommitFileDiff/compactLinePayload";
import { WorkingTreeFileDiffView } from "./WorkingTreeFileDiffView";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/settings/settingsStore", () => ({
	useSetting: (name: string) =>
		({
			CommitDiffViewMode: "SideBySide",
			CommitDiffContextLines: 3,
			CommitDiffLineDisplayMode: "FullFile",
			CommitDiffWrapLines: false,
			CommitDiffIgnoreWhitespace: false,
		})[name],
}));
vi.mock("../CommitFileDiff/DiffToolbarControls", () => ({
	DiffToolbarControls: () => null,
}));

const props = { file: file(), repositoryId: "harbor", onClose: vi.fn() };
const send = vi.mocked(sendRequestWithResponse);
const payload = () =>
	diff({ compactLinesGzipBase64: "fixture", compactLineCount: 2 });
const rows = [addition(1, "First"), addition(2, "Second")];
const region = { name: "Side-by-side file diff" };
beforeEach(() => {
	send.mockReset();
	vi.spyOn(HTMLElement.prototype, "offsetHeight", "get").mockReturnValue(240);
});
afterEach(() => vi.restoreAllMocks());

it("restores scroll and keyboard focus after the replacement rows decode", async () => {
	const user = userEvent.setup();
	const pending = deferred<CommitFileDiffLine[]>();
	vi.spyOn(compact, "loadCompactLines")
		.mockResolvedValueOnce(rows)
		.mockReturnValueOnce(pending.promise);
	send
		.mockResolvedValueOnce(payload())
		.mockResolvedValueOnce(undefined)
		.mockResolvedValueOnce(payload());
	render(<WorkingTreeFileDiffView {...props} />);
	const viewport = await screen.findByRole("region", region);
	viewport.scrollTop = 72;
	await user.click(
		await screen.findByRole("button", { name: "Unstage addition at line 1" }),
	);
	await waitFor(() =>
		expect(compact.loadCompactLines).toHaveBeenCalledTimes(2),
	);
	expect(
		screen.queryByRole("button", { name: "Unstage addition at line 1" }),
	).toBeNull();
	await act(async () => pending.resolve([addition(1, "Second")]));
	const next = await screen.findByRole("region", region);
	expect(next).toHaveFocus();
	expect(next.scrollTop).toBe(72);
	expect(screen.getByText("Second")).toBeVisible();
	expect(screen.queryByText("First")).toBeNull();
});

it("keeps focus on Close if the user tabs away during decompression", async () => {
	const user = userEvent.setup();
	const pending = deferred<CommitFileDiffLine[]>();
	vi.spyOn(compact, "loadCompactLines")
		.mockResolvedValueOnce(rows)
		.mockReturnValueOnce(pending.promise);
	send
		.mockResolvedValueOnce(payload())
		.mockResolvedValueOnce(undefined)
		.mockResolvedValueOnce(payload());
	render(<WorkingTreeFileDiffView {...props} />);
	await user.click(
		await screen.findByRole("button", { name: /Unstage hunk starting/ }),
	);
	await waitFor(() =>
		expect(compact.loadCompactLines).toHaveBeenCalledTimes(2),
	);
	const close = screen.getByRole("button", { name: "Close diff" });
	close.focus();
	await act(async () => pending.resolve([addition(1, "Remaining")]));
	expect(await screen.findByText("Remaining")).toBeVisible();
	expect(close).toHaveFocus();
	expect(send.mock.calls[1][0].commandType).toBe("UnstageWorkingTreeHunk");
});

it("does not restore a previous file's decode failure over the next file", async () => {
	const first = deferred<CommitFileDiffLine[]>();
	vi.spyOn(compact, "loadCompactLines")
		.mockReturnValueOnce(first.promise)
		.mockResolvedValueOnce([]);
	send.mockResolvedValueOnce(payload()).mockResolvedValueOnce(payload());
	const view = render(<WorkingTreeFileDiffView {...props} />);
	await waitFor(() => expect(compact.loadCompactLines).toHaveBeenCalledOnce());
	view.rerender(
		<WorkingTreeFileDiffView {...props} file={file({ path: "other.txt" })} />,
	);
	expect(await screen.findByText("No textual differences.")).toBeVisible();
	await act(async () => first.reject(new Error("old payload")));
	expect(screen.queryByRole("alert")).toBeNull();
	expect(screen.getByText("No textual differences.")).toBeVisible();
});

it("explains a decode failure and removes the previous file's actions", async () => {
	vi.spyOn(compact, "loadCompactLines")
		.mockResolvedValueOnce(rows)
		.mockRejectedValueOnce(new Error("Damaged compressed diff"));
	send.mockResolvedValueOnce(payload()).mockResolvedValueOnce(payload());
	const view = render(<WorkingTreeFileDiffView {...props} />);
	expect(await screen.findByText("First")).toBeVisible();
	view.rerender(
		<WorkingTreeFileDiffView {...props} file={file({ path: "other.txt" })} />,
	);
	expect(await screen.findByRole("alert")).toHaveTextContent(
		"Damaged compressed diff",
	);
	expect(screen.queryByRole("button", { name: /Unstage addition/ })).toBeNull();
	expect(screen.getByRole("button", { name: "Close diff" })).toBeEnabled();
});
