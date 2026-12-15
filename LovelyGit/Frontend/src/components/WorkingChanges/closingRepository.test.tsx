// @vitest-environment jsdom
import { act, renderHook } from "@testing-library/react";
import { expect, it, vi } from "vitest";
import { sendRequestWithResponse } from "@/lib/commands";
import {
	editCommitDraft,
	getCommitDraft,
	withRepositoryClose,
} from "@/lib/commitDrafts";
import { deferred } from "@/test/remoteSync";
import { emptyResponse, file } from "@/test/workingChangesPanel";
import { useCommitComposer } from "./useCommitComposer";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/settings/settingsStore", () => ({ useSetting: () => false }));

it("rejects stale discard approval without touching the newer draft or native list", async () => {
	const id = "stale-draft";
	editCommitDraft(id, { title: "Original", body: "" });
	const confirmed = getCommitDraft(id);
	editCommitDraft(id, { title: "Newer", body: "" });
	const remove = vi.fn();
	await expect(withRepositoryClose(id, confirmed, remove)).rejects.toThrow(
		/draft/,
	);
	expect(remove).not.toHaveBeenCalled();
	expect(getCommitDraft(id).normal.title).toBe("Newer");
});

it("locks edits and both old and new submit handlers during removal and releases them after failure", async () => {
	const id = "closing-draft";
	editCommitDraft(id, { title: "Keep me", body: "" });
	const changes = {
		...emptyResponse(),
		totalCount: 1,
		staged: [file("Staged")],
	};
	const { result } = renderHook(() =>
		useCommitComposer(id, changes, vi.fn(), vi.fn(), vi.fn()),
	);
	const submit = result.current.commitStagedChanges;
	const pending = deferred<void>();
	let close!: Promise<void>;
	act(() => {
		close = withRepositoryClose(id, getCommitDraft(id), () => pending.promise);
	});
	expect(result.current.isClosing).toBe(true);
	await act(async () => {
		result.current.setCommitTitle("Late input");
		await submit();
		await result.current.commitStagedChanges();
	});
	expect(sendRequestWithResponse).not.toHaveBeenCalled();
	expect(result.current.commitTitle).toBe("Keep me");
	await act(async () => {
		pending.reject(new Error("List locked"));
		await expect(close).rejects.toThrow("List locked");
	});
	expect(result.current.isClosing).toBe(false);
	act(() => result.current.setCommitTitle("Updated"));
	expect(result.current.commitTitle).toBe("Updated");
	vi.mocked(sendRequestWithResponse).mockResolvedValueOnce({});
	await act(() => result.current.commitStagedChanges());
	expect(sendRequestWithResponse).toHaveBeenCalledOnce();
	expect(result.current.commitTitle).toBe("");
});
