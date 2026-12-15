// @vitest-environment jsdom
import { act, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ComponentProps } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import { sendRequestWithResponse } from "@/lib/commands";
import { deferred } from "@/test/remoteSync";
import { addition, diff, file } from "@/test/workingDiff";
import type { SideBySideDiff } from "../CommitFileDiff/SideBySideDiff";
import { WorkingTreeFileDiffView } from "./WorkingTreeFileDiffView";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/settings/settingsStore", () => ({
	useSetting: (name: string) =>
		({
			CommitDiffViewMode: "SideBySide",
			CommitDiffIgnoreWhitespace: false,
			CommitDiffContextLines: 3,
			CommitDiffWrapLines: false,
			CommitDiffLineDisplayMode: "FullFile",
		})[name],
}));
vi.mock("../CommitFileDiff/DiffToolbarControls", () => ({
	DiffToolbarControls: () => null,
}));
vi.mock("../CommitFileDiff/compactLinePayload", () => ({
	hasCompactLinePayload: (data: ReturnType<typeof diff>) =>
		Boolean(data.compactLinesGzipBase64),
	loadCompactLines: async () => [addition(1, "first"), addition(2, "second")],
	releaseCompactLines: vi.fn(),
}));
// Keep the actual diff and compact payload components, replacing only the virtual viewport.
vi.mock("../CommitFileDiff/SideBySideDiff", () => ({
	SideBySideDiff: ({
		lines,
		isLineActionBusy,
		onStageLine,
		onUnstageLine,
		onStageHunk,
	}: ComponentProps<typeof SideBySideDiff>) => {
		const changes = lines.flatMap((row) =>
			row.kind === "line" ? [row.line] : [],
		);
		return (
			<div>
				{changes.map((line) => (
					<button
						key={line.newLineNumber}
						disabled={isLineActionBusy}
						type="button"
						onClick={() => (onStageLine ?? onUnstageLine)?.(line)}
					>
						{line.newText}
					</button>
				))}
				{onStageHunk && (
					<button
						type="button"
						disabled={isLineActionBusy}
						onClick={() => onStageHunk(changes)}
					>
						Hunk
					</button>
				)}
			</div>
		);
	},
}));
const send = vi.mocked(sendRequestWithResponse);
const newFile = file({ group: "Untracked", status: "Added" });
const two = diff({
	status: "Added",
	lines: [addition(1, "first"), addition(2, "second")],
});
const remaining = diff({ lines: [addition(2, "second")] });
const props = { file: newFile, repositoryId: "one", onClose: vi.fn() };
beforeEach(() => {
	send.mockReset();
	vi.clearAllMocks();
});

it.each([
	false,
	true,
])("waits for Git, then stages the next line against the updated index (compact %s)", async (compact) => {
	const user = userEvent.setup();
	const change = vi.fn();
	const held = deferred<void>();
	send
		.mockResolvedValueOnce(
			compact
				? diff({ compactLinesGzipBase64: "encoded", compactLineCount: 2 })
				: two,
		)
		.mockReturnValueOnce(held.promise)
		.mockResolvedValueOnce(remaining)
		.mockResolvedValueOnce(undefined)
		.mockResolvedValueOnce(diff({ hasDifferences: false }));
	render(<WorkingTreeFileDiffView {...props} onChange={change} />);
	await user.click(await screen.findByRole("button", { name: "first" }));
	expect(screen.getByRole("button", { name: "first" })).toBeDisabled();
	expect(screen.getByRole("button", { name: "second" })).toBeDisabled();
	expect(change).not.toHaveBeenCalled();
	await act(async () => held.resolve());
	await waitFor(() => expect(send).toHaveBeenCalledTimes(3));
	expect(send.mock.calls[2][0].arguments).toMatchObject({
		group: "Unstaged",
		repositoryId: "one",
	});
	expect(screen.queryByRole("button", { name: "first" })).toBeNull();
	await user.click(await screen.findByRole("button", { name: "second" }));
	expect(send.mock.calls[3][0].arguments).toMatchObject({
		group: "Unstaged",
		newLineNumber: 2,
		newText: "second",
	});
	expect(
		await screen.findByRole("heading", { name: "Selection staged" }),
	).toBeVisible();
	expect(change).toHaveBeenCalledTimes(2);
	await user.click(
		screen.getByRole("button", { name: "Back to working changes" }),
	);
	expect(props.onClose).toHaveBeenCalledOnce();
});

it("retries only the read if a successful hunk's refresh fails", async () => {
	const user = userEvent.setup();
	send
		.mockResolvedValueOnce(two)
		.mockResolvedValueOnce(undefined)
		.mockRejectedValueOnce(new Error("Drive disconnected"))
		.mockResolvedValueOnce(remaining);
	render(<WorkingTreeFileDiffView {...props} />);
	await user.click(await screen.findByRole("button", { name: "Hunk" }));
	const alert = await screen.findByRole("alert");
	expect(alert).toHaveTextContent("Selection staged");
	expect(alert).toHaveTextContent("Drive disconnected");
	await user.click(screen.getByRole("button", { name: "Retry" }));
	expect(await screen.findByRole("button", { name: "second" })).toBeEnabled();
	expect(send.mock.calls.map(([c]) => c.commandType)).toEqual([
		"GetWorkingTreeFileDiff",
		"StageWorkingTreeHunk",
		"GetWorkingTreeFileDiff",
		"GetWorkingTreeFileDiff",
	]);
});

it("reloads a rejected selection without claiming success or updating the list", async () => {
	const user = userEvent.setup();
	const onChange = vi.fn();
	send
		.mockResolvedValueOnce(two)
		.mockRejectedValueOnce(new Error("Stale selection"))
		.mockResolvedValueOnce(remaining);
	render(<WorkingTreeFileDiffView {...props} onChange={onChange} />);
	await user.click(await screen.findByRole("button", { name: "first" }));
	expect(await screen.findByRole("alert")).toHaveTextContent("Stale selection");
	expect(onChange).not.toHaveBeenCalled();
	await user.click(screen.getByRole("button", { name: "Retry" }));
	expect(await screen.findByRole("button", { name: "second" })).toBeEnabled();
	expect(send.mock.calls[2][0].arguments).toMatchObject({ group: "Untracked" });
});

it("does not read a missing index entry after unstaging a whole addition", async () => {
	const user = userEvent.setup();
	send
		.mockResolvedValueOnce(
			diff({ status: "Added", lines: [addition(1, "only")] }),
		)
		.mockResolvedValueOnce(undefined);
	render(
		<WorkingTreeFileDiffView {...props} file={file({ status: "Added" })} />,
	);
	await user.click(await screen.findByRole("button", { name: "only" }));
	expect(
		await screen.findByRole("heading", { name: "Selection unstaged" }),
	).toBeVisible();
	expect(send).toHaveBeenCalledTimes(2);
});

it("isolates a late write failure from a different checkout with the same filename", async () => {
	const user = userEvent.setup();
	const held = deferred<void>();
	send
		.mockResolvedValueOnce(two)
		.mockReturnValueOnce(held.promise)
		.mockResolvedValueOnce(remaining);
	const view = render(<WorkingTreeFileDiffView {...props} />);
	await user.click(await screen.findByRole("button", { name: "first" }));
	view.rerender(<WorkingTreeFileDiffView {...props} repositoryId="two" />);
	await screen.findByRole("button", { name: "second" });
	await act(async () => held.reject(new Error("Other workspace")));
	expect(screen.queryByText("Other workspace")).toBeNull();
	expect(screen.getByRole("button", { name: "second" })).toBeEnabled();
});

it("retries the list independently when Git succeeds and the parent refresh throws", async () => {
	const user = userEvent.setup();
	const change = vi
		.fn()
		.mockImplementationOnce(() => {
			throw new Error("offline");
		})
		.mockResolvedValue(undefined);
	send
		.mockResolvedValueOnce(two)
		.mockResolvedValueOnce(undefined)
		.mockResolvedValueOnce(remaining);
	render(<WorkingTreeFileDiffView {...props} onChange={change} />);
	await user.click(await screen.findByRole("button", { name: "first" }));
	expect(await screen.findByRole("alert")).toHaveTextContent(
		"Git updated the index",
	);
	await user.click(screen.getByRole("button", { name: "Refresh list" }));
	expect(screen.queryByRole("alert")).toBeNull();
	expect(change).toHaveBeenCalledTimes(2);
	expect(send).toHaveBeenCalledTimes(3);
	expect(screen.getByRole("button", { name: "second" })).toBeEnabled();
});
