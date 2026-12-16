// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import type {
	CommitChangedFile,
	CommitDetailsResponse,
	RepositoryRefItem,
} from "@/generated/types";
import { CommitDetails } from "./CommitDetails";

const useCommitDetails = vi.hoisted(() => vi.fn());
const useCommitDetailsRefs = vi.hoisted(() => vi.fn());

vi.mock("./useCommitDetails", () => ({ useCommitDetails }));
vi.mock("./useCommitDetailsRefs", () => ({ useCommitDetailsRefs }));

describe("CommitDetails collection identity", () => {
	it("keeps the header and references distinct when the selected full hash matches", () => {
		const diagnostics = vi.spyOn(console, "error");
		try {
			useCommitDetails.mockReturnValue(loadedDetails("a", "first"));
			useCommitDetailsRefs.mockReturnValue(references("a"));
			const view = render(detailsElement("a".repeat(40)));
			useCommitDetails.mockReturnValue(loadedDetails("b", "second"));
			useCommitDetailsRefs.mockReturnValue(references("b"));
			view.rerender(detailsElement("b".repeat(40)));

			expect(screen.getByRole("heading", { name: "Commit b" })).toBeVisible();
			expect(screen.queryByRole("heading", { name: "Commit a" })).toBeNull();
			expect(
				screen.getByRole("region", { name: "Commit references" }),
			).toBeVisible();
			expect(diagnostics).not.toHaveBeenCalled();
		} finally {
			diagnostics.mockRestore();
		}
	});

	it("starts reference and file collections fresh for another commit", async () => {
		const user = userEvent.setup();
		useCommitDetails.mockReturnValue(loadedDetails("a", "old"));
		useCommitDetailsRefs.mockReturnValue(references("a"));
		const view = render(detailsElement("a"));

		await user.click(
			screen.getByRole("button", { name: "Show all 7 references" }),
		);
		await user.type(
			screen.getByRole("textbox", { name: "Filter commit references" }),
			"missing",
		);
		const oldFileList = document.querySelector(
			"[data-changed-files-list='virtual']",
		);
		expect(oldFileList).toBeInstanceOf(HTMLElement);
		if (!(oldFileList instanceof HTMLElement)) return;
		oldFileList.scrollTop = 2_000;

		useCommitDetails.mockReturnValue(loadedDetails("b", "new"));
		useCommitDetailsRefs.mockReturnValue(references("b"));
		view.rerender(detailsElement("b"));

		expect(
			screen.queryByRole("textbox", { name: "Filter commit references" }),
		).toBeNull();
		expect(
			screen.getByRole("button", { name: "Show all 7 references" }),
		).toHaveAttribute("aria-expanded", "false");
		const newFileList = document.querySelector(
			"[data-changed-files-list='virtual']",
		);
		expect(newFileList).not.toBe(oldFileList);
		expect(newFileList).toHaveProperty("scrollTop", 0);
	});

	it("resets files but preserves references for another merge parent", async () => {
		const user = userEvent.setup();
		useCommitDetails.mockReturnValue(loadedDetails("a", "parent-1", 0));
		useCommitDetailsRefs.mockReturnValue(references("a"));
		const view = render(detailsElement("a", 0));

		await user.click(
			screen.getByRole("button", { name: "Show all 7 references" }),
		);
		await user.type(
			screen.getByRole("textbox", { name: "Filter commit references" }),
			"missing",
		);
		const oldFileList = document.querySelector(
			"[data-changed-files-list='virtual']",
		);
		expect(oldFileList).toBeInstanceOf(HTMLElement);
		if (!(oldFileList instanceof HTMLElement)) return;
		oldFileList.scrollTop = 2_000;

		useCommitDetails.mockReturnValue(loadedDetails("a", "parent-2", 1));
		view.rerender(detailsElement("a", 1));

		expect(
			screen.getByRole("textbox", { name: "Filter commit references" }),
		).toHaveValue("missing");
		const newFileList = document.querySelector(
			"[data-changed-files-list='virtual']",
		);
		expect(newFileList).not.toBe(oldFileList);
		expect(newFileList).toHaveProperty("scrollTop", 0);
	});
});

function detailsElement(commitHash: string, parentIndex = 0) {
	return (
		<CommitDetails
			commitHash={commitHash}
			onOpenFileBlame={vi.fn()}
			onOpenFileHistory={vi.fn()}
			onParentIndexChange={vi.fn()}
			onSelectFile={vi.fn()}
			parentIndex={parentIndex}
			repositoryId="repo"
		/>
	);
}

function loadedDetails(hash: string, prefix: string, parentIndex = 0) {
	return {
		retry: vi.fn(),
		state: {
			comparisonParentIndex: parentIndex,
			details: details(hash, prefix),
			isRefreshing: false,
			refreshError: null,
			status: "loaded",
		},
	};
}

function details(hash: string, prefix: string): CommitDetailsResponse {
	return {
		author: "Ada",
		body: "",
		changedFiles: files(prefix),
		date: 1,
		email: "ada@example.test",
		hash: hash.repeat(40),
		hasLineStats: true,
		hasUnavailableObjects: false,
		message: `Commit ${hash}`,
		parents: [],
		signatureKind: "None",
		stats: { additions: 20, deletions: 0 },
		subject: `Commit ${hash}`,
	};
}

function files(prefix: string): CommitChangedFile[] {
	return Array.from({ length: 20 }, (_, index) => ({
		additions: 1,
		deletions: 0,
		isBinary: false,
		oldPath: null,
		path: `${prefix}/file-${index}.txt`,
		status: "Modified",
	}));
}

function references(commitHash: string): RepositoryRefItem[] {
	return Array.from({ length: 7 }, (_, index) => ({
		commitHash,
		kind: "Local",
		name: `branch-${index}`,
		remoteUrl: null,
	}));
}
