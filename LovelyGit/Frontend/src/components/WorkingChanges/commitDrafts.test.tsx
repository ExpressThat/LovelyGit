// @vitest-environment jsdom

import { act, renderHook } from "@testing-library/react";
import { beforeEach, expect, it, vi } from "vitest";
import { sendRequestWithResponse } from "@/lib/commands";
import { forgetCommitDraft } from "@/lib/commitDrafts";
import { emptyResponse, file } from "@/test/workingChangesPanel";
import { useWorkingChangesPanelActions } from "./useWorkingChangesPanelActions";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/settings/settingsStore", () => ({ useSetting: () => false }));
const send = vi.mocked(sendRequestWithResponse);
const changes = {
	...emptyResponse(),
	totalCount: 1,
	staged: [{ ...file("Staged"), path: "note.txt" }],
};
const head = {
	title: "Existing",
	body: "Description",
	hash: "a".repeat(40),
	headReference: "refs/heads/main",
	firstParentHash: null,
	parentCount: 0,
};
beforeEach(() => {
	send.mockReset();
});

function open(id: string, onCommitSuccess = vi.fn()) {
	return renderHook(
		(repositoryId: string) =>
			useWorkingChangesPanelActions({
				repositoryId,
				changes,
				onCommitSuccess,
				onRefresh: vi.fn(),
				clearOptimisticChanges: vi.fn(),
				isOptimisticChangesCurrent: () => true,
				setOptimisticChanges: vi.fn(),
			}),
		{ initialProps: id },
	);
}

it("keeps exact text when the panel closes, a repository disconnects or the active tab changes", () => {
	const first = open("draft-a");
	act(() => {
		first.result.current.setCommitTitle("Fix 日本語");
		first.result.current.setCommitBody("Review\n\n  details  ");
	});
	first.rerender("draft-b");
	expect(first.result.current.commitTitle).toBe("");
	expect(first.result.current.commitBody).toBe("");
	act(() => first.result.current.setCommitTitle("Other tab"));
	first.unmount();
	const restored = open("draft-a");
	expect(restored.result.current.commitTitle).toBe("Fix 日本語");
	expect(restored.result.current.commitBody).toBe("Review\n\n  details  ");
	restored.rerender("draft-b");
	expect(restored.result.current.commitTitle).toBe("Other tab");
	expect(send).not.toHaveBeenCalled();
});

it("retains failed drafts and clears them only after Git succeeds, even if refresh fails", async () => {
	const refresh = vi.fn().mockRejectedValue(new Error("Refresh failed"));
	const form = open("draft-failure", refresh);
	act(() => form.result.current.setCommitTitle("Retry me"));
	send
		.mockRejectedValueOnce(new Error("Signing failed"))
		.mockResolvedValueOnce({});
	await act(() => form.result.current.commitStagedChanges());
	expect(form.result.current.actionError).toBe("Signing failed");
	expect(form.result.current.isBusy).toBe(false);
	form.unmount();
	const retry = open("draft-failure", refresh);
	expect(retry.result.current.commitTitle).toBe("Retry me");
	await act(() => retry.result.current.commitStagedChanges());
	expect(retry.result.current.actionError).toMatch(
		/committed.*Refresh failed/i,
	);
	expect(retry.result.current.commitTitle).toBe("");
	expect(refresh).toHaveBeenCalledOnce();
	expect(send).toHaveBeenCalledTimes(2);
	retry.unmount();
	expect(open("draft-failure").result.current.commitTitle).toBe("");
});

it("blocks duplicate commits across panel remounts and clears the visible draft on completion", async () => {
	let finish!: () => void;
	send.mockReturnValueOnce(
		new Promise((resolve) => {
			finish = () => resolve({});
		}),
	);
	const first = open("pending");
	act(() => first.result.current.setCommitTitle("Only once"));
	let pending!: Promise<void>;
	act(() => {
		pending = first.result.current.commitStagedChanges();
	});
	first.unmount();
	const next = open("pending");
	expect(next.result.current.isBusy).toBe(true);
	await act(() => next.result.current.commitStagedChanges());
	expect(send).toHaveBeenCalledTimes(1);
	await act(async () => {
		finish();
		await pending;
	});
	expect(next.result.current.isBusy).toBe(false);
	expect(next.result.current.commitTitle).toBe("");
});

it("requires a fresh amend opt-in and reuses edits only for the same preview hash", async () => {
	const first = open("amending");
	act(() => first.result.current.setCommitTitle("Next draft"));
	send.mockResolvedValueOnce(head);
	await act(() => first.result.current.toggleAmend(true));
	act(() => first.result.current.setCommitBody("My edit"));
	first.unmount();
	const reopened = open("amending");
	expect(reopened.result.current.isAmending).toBe(false);
	expect(reopened.result.current.commitTitle).toBe("Next draft");
	send
		.mockResolvedValueOnce(head)
		.mockRejectedValueOnce(new Error("HEAD changed"));
	await act(() => reopened.result.current.toggleAmend(true));
	expect(reopened.result.current.commitBody).toBe("My edit");
	await act(() => reopened.result.current.commitStagedChanges());
	expect(send).toHaveBeenLastCalledWith(
		expect.objectContaining({
			commandType: "CommitStagedChanges",
			arguments: expect.objectContaining({
				amend: true,
				expectedHeadHash: head.hash,
				expectedHeadReference: head.headReference,
				body: "My edit",
			}),
		}),
		{ timeoutMs: 120_000 },
	);
	expect(reopened.result.current.actionError).toBe("HEAD changed");
	expect(reopened.result.current.commitBody).toBe("My edit");
	await act(() => reopened.result.current.toggleAmend(false));
	send.mockResolvedValueOnce({
		...head,
		hash: "b".repeat(40),
		title: "New tip",
		body: "New body",
	});
	await act(() => reopened.result.current.toggleAmend(true));
	expect(reopened.result.current.commitTitle).toBe("New tip");
	expect(reopened.result.current.commitBody).toBe("New body");
	send.mockResolvedValueOnce({});
	await act(() => reopened.result.current.commitStagedChanges());
	expect(reopened.result.current.isAmending).toBe(false);
	expect(reopened.result.current.commitTitle).toBe("Next draft");
});

it("ignores a late HEAD preview for a previous tab", async () => {
	let finish!: () => void;
	send.mockReturnValueOnce(
		new Promise((resolve) => {
			finish = () => resolve(head);
		}),
	);
	const form = open("preview-a");
	let pending!: Promise<void>;
	act(() => {
		pending = form.result.current.toggleAmend(true);
	});
	form.rerender("preview-b");
	act(() => form.result.current.setCommitTitle("Keep this"));
	await act(async () => {
		finish();
		await pending;
	});
	expect(form.result.current.isAmending).toBe(false);
	expect(form.result.current.commitTitle).toBe("Keep this");
	expect(form.result.current.isBusy).toBe(false);
});

it("a late success cannot clear a draft created after removing the saved tab", async () => {
	let finish!: () => void;
	send.mockReturnValueOnce(
		new Promise((resolve) => {
			finish = () => resolve({});
		}),
	);
	const first = open("removed");
	act(() => first.result.current.setCommitTitle("Old"));
	let pending!: Promise<void>;
	act(() => {
		pending = first.result.current.commitStagedChanges();
	});
	first.unmount();
	forgetCommitDraft("removed");
	const next = open("removed");
	expect(next.result.current.commitTitle).toBe("");
	act(() => next.result.current.setCommitTitle("Reopened"));
	await act(async () => {
		finish();
		await pending;
	});
	expect(next.result.current.commitTitle).toBe("Reopened");
	expect(next.result.current.isBusy).toBe(false);
});

it("reports a delayed timeout in the reopened panel and keeps the message for review", async () => {
	let fail!: (reason: Error) => void;
	send.mockReturnValueOnce(
		new Promise((_, reject) => {
			fail = reject;
		}),
	);
	const first = open("slow-hook");
	act(() => first.result.current.setCommitTitle("Check before retry"));
	let pending!: Promise<void>;
	act(() => {
		pending = first.result.current.commitStagedChanges();
	});
	first.unmount();
	const next = open("slow-hook");
	await act(async () => {
		fail(new Error("Timed out waiting for 'CommitStagedChanges' response."));
		await pending;
	});
	expect(next.result.current.actionError).toMatch(
		/Check.*history before retrying/,
	);
	expect(next.result.current.commitTitle).toBe("Check before retry");
	expect(next.result.current.isBusy).toBe(false);
	expect(send).toHaveBeenCalledTimes(1);
	expect(send).toHaveBeenCalledWith(
		expect.objectContaining({ commandType: "CommitStagedChanges" }),
		{ timeoutMs: 120_000 },
	);
});
