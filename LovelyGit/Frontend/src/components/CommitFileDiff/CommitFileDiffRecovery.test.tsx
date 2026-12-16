// @vitest-environment jsdom

import { act, fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, expect, it, vi } from "vitest";
import type { CommitFileDiffResponse } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { clearCommitFileDiffCache } from "@/lib/commitFileDiffCache";
import { invalidateRepositoryView } from "@/lib/invalidateRepositoryView";
import { deferred } from "@/test/remoteSync";
import { diff, file } from "@/test/workingDiff";
import { CommitFileDiffView } from "./CommitFileDiffView";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/settings/settingsStore", () => ({
	setSetting: vi.fn(),
	useSetting: (name: string) =>
		({
			CommitDiffContextLines: 3,
			CommitDiffIgnoreWhitespace: false,
			CommitDiffLineDisplayMode: "Changes",
			CommitDiffViewMode: "Combined",
			CommitDiffWrapLines: false,
		})[name],
}));

const send = vi.mocked(sendRequestWithResponse);
const fresh = diff({
	commitHash: "abcd",
	viewMode: "Combined",
	hasDifferences: false,
});
const binary = { ...fresh, isBinary: true };
const empty = "No textual differences.";
const unavailable = "Binary file diff is not available.";

function view(repositoryId = "repo", path = fresh.path) {
	return (
		<CommitFileDiffView
			commitHash="abcd"
			file={file({ path })}
			onClose={vi.fn()}
			parentIndex={0}
			repositoryId={repositoryId}
		/>
	);
}

beforeEach(() => {
	clearCommitFileDiffCache();
	send.mockReset();
});

it("shares one pending read across A → B → A without showing B's late reply", async () => {
	const a = deferred<CommitFileDiffResponse>();
	const b = deferred<CommitFileDiffResponse>();
	send
		.mockReturnValueOnce(a.promise)
		.mockReturnValueOnce(b.promise)
		.mockReturnValue(a.promise);
	const { rerender } = render(view());
	rerender(view("repo", "b.txt"));
	rerender(view());
	expect(send).toHaveBeenCalledTimes(2);
	await act(async () => a.resolve(fresh));
	expect(screen.getByText(empty)).toBeVisible();
	await act(async () => b.resolve({ ...binary, path: "b.txt" }));
	expect(screen.queryByText(unavailable)).toBeNull();
	expect(screen.getByText(empty)).toBeVisible();
});

it("drops completed comparisons on reconnect and preserves other tabs", async () => {
	send
		.mockResolvedValueOnce(binary)
		.mockResolvedValueOnce(binary)
		.mockResolvedValue(fresh);
	const { rerender } = render(view());
	await screen.findByText(unavailable);
	rerender(view("repo-2"));
	await screen.findByText(unavailable);
	invalidateRepositoryView("repo");
	rerender(view());
	expect(await screen.findByText(empty)).toBeVisible();
	rerender(view("repo-2"));
	expect(screen.getByText(unavailable)).toBeVisible();
	expect(send).toHaveBeenCalledTimes(3);
});

it("distinguishes unknown totals from verified zero counts in the header", async () => {
	send.mockResolvedValue(fresh);
	const selection = { ...file(), hasLineStats: false };
	const props = {
		commitHash: "abcd",
		onClose: vi.fn(),
		parentIndex: 0,
		repositoryId: "repo",
	};
	const { rerender } = render(
		<CommitFileDiffView {...props} file={selection} />,
	);
	await screen.findByText(empty);
	expect(screen.queryByText("+0 -0")).toBeNull();
	rerender(<CommitFileDiffView {...props} file={file()} />);
	expect(screen.getByText("+0 -0")).toBeVisible();
	expect(send).toHaveBeenCalledTimes(1);
});

it("keeps a failed retry actionable even when the bridge returns no message", async () => {
	send
		.mockRejectedValueOnce(new Error(""))
		.mockRejectedValueOnce("timeout")
		.mockResolvedValueOnce(fresh);
	render(view());
	expect(await screen.findByRole("alert")).toHaveTextContent(
		"Failed to load file diff.",
	);
	fireEvent.click(screen.getByRole("button", { name: "Retry" }));
	expect(await screen.findByRole("alert")).toHaveTextContent(
		"Check the repository and retry.",
	);
	fireEvent.click(screen.getByRole("button", { name: "Retry" }));
	expect(await screen.findByText(empty)).toBeVisible();
});

it.each([
	"success",
	"failure",
])("isolates a stale %s while the replacement is pending", async (outcome) => {
	const stale = deferred<CommitFileDiffResponse>();
	const replacement = deferred<CommitFileDiffResponse>();
	send.mockReturnValueOnce(stale.promise).mockReturnValue(replacement.promise);
	render(view()).unmount();
	invalidateRepositoryView("repo");
	const second = render(view());
	await act(async () => {
		if (outcome === "success") stale.resolve(binary);
		else stale.reject(new Error("Old checkout disappeared"));
	});
	second.unmount();
	render(view());
	expect(screen.getByRole("status")).toBeVisible();
	expect(send).toHaveBeenCalledTimes(2);
	await act(async () => replacement.resolve(fresh));
	expect(screen.getByText(empty)).toBeVisible();
	expect(screen.queryByRole("alert")).toBeNull();
});

it.each([
	{ commitHash: "1234" },
	{ path: "src/FILE.txt" },
	{ viewMode: "SideBySide" as const },
])("refuses a mismatched reply %o and restores focus on retry", async (wrong) => {
	send
		.mockResolvedValueOnce({ ...binary, ...wrong })
		.mockResolvedValueOnce(fresh);
	render(view());
	expect(await screen.findByRole("alert")).toHaveTextContent(/does not match/i);
	expect(screen.queryByText(unavailable)).toBeNull();
	const retry = screen.getByRole("button", { name: "Retry" });
	retry.focus();
	fireEvent.click(retry);
	expect(await screen.findByText(empty)).toBeVisible();
	expect(screen.getByRole("button", { name: "Close diff" })).toHaveFocus();
	expect(send).toHaveBeenCalledTimes(2);
});
