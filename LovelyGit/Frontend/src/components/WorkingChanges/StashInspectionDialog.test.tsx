// @vitest-environment jsdom

import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { CommitChangedFile, RepositoryStashItem } from "@/generated/types";
import { StashInspectionDialog } from "./StashInspectionDialog";
import { useStashInspection } from "./useStashInspection";

vi.mock("./useStashInspection", () => ({ useStashInspection: vi.fn() }));
vi.mock("./StashInspectionFileList", () => ({
	StashInspectionFileList: ({
		files,
		onSelect,
	}: {
		files: Array<{ file: CommitChangedFile }>;
		onSelect: (file: unknown) => void;
	}) => (
		<button onClick={() => onSelect(files[0])} type="button">
			Select {files[0]?.file.path}
		</button>
	),
}));
vi.mock("../CommitFileDiff/CommitFileDiffView", () => ({
	CommitFileDiffView: ({
		commitHash,
		file,
		onClose,
	}: {
		commitHash: string;
		file: CommitChangedFile;
		onClose: () => void;
	}) => (
		<div>
			<span>
				Diff {commitHash}:{file.path}
			</span>
			<button onClick={onClose} type="button">
				Close diff
			</button>
		</div>
	),
}));

const inspect = vi.mocked(useStashInspection);
const retry = vi.fn();
const stash: RepositoryStashItem = {
	commitHash: "stash-commit",
	createdAtUnixSeconds: 1_700_000_000,
	message: "checkpoint",
	selector: "stash@{0}",
};
const changedFile: CommitChangedFile = {
	additions: 2,
	deletions: 1,
	isBinary: false,
	oldPath: null,
	path: "src/app.ts",
	status: "Modified",
};

describe("StashInspectionDialog", () => {
	beforeEach(() => vi.clearAllMocks());

	it("opens a selected tracked file without a suspense throttle", async () => {
		const user = userEvent.setup();
		inspect.mockReturnValue({
			retry,
			state: {
				files: [
					{ commitHash: "stash-commit", file: changedFile, source: "Tracked" },
				],
				status: "loaded",
				tracked: details(),
				untracked: null,
			},
		});
		render(
			<StashInspectionDialog
				onClose={vi.fn()}
				repositoryId="repo"
				stash={stash}
			/>,
		);

		expect(screen.getByText("Inspect stash@{0}")).toBeVisible();
		expect(screen.getByText("checkpoint · Read-only")).toHaveAttribute(
			"title",
			"checkpoint · Read-only",
		);
		expect(screen.getByText("1 file")).toBeVisible();
		await user.click(screen.getByRole("button", { name: "Select src/app.ts" }));
		await waitFor(() =>
			expect(screen.getByText("Diff stash-commit:src/app.ts")).toBeVisible(),
		);
		await user.click(screen.getByRole("button", { name: "Close diff" }));
		await waitFor(() =>
			expect(screen.getByText("Choose a stashed file")).toBeVisible(),
		);
	});

	it("uses a stacked compact layout before the wide inspection breakpoint", () => {
		inspect.mockReturnValue({
			retry,
			state: {
				files: [
					{ commitHash: "stash-commit", file: changedFile, source: "Tracked" },
				],
				status: "loaded",
				tracked: details(),
				untracked: null,
			},
		});
		render(
			<StashInspectionDialog
				onClose={vi.fn()}
				repositoryId="repo"
				stash={stash}
			/>,
		);

		const layout = document.querySelector("[data-stash-inspection-layout]");
		expect(layout).toHaveClass(
			"min-w-0",
			"grid-rows-[minmax(128px,35%)_minmax(0,1fr)]",
			"min-[960px]:grid-cols-[minmax(230px,320px)_minmax(0,1fr)]",
		);
	});

	it.each([
		false,
		true,
	])("only labels nonempty untracked snapshots (has files %s)", (hasFiles) => {
		const untracked = {
			...details(),
			changedFiles: hasFiles ? [changedFile] : [],
		};
		inspect.mockReturnValue({
			retry,
			state: {
				status: "loaded",
				tracked: details(),
				untracked,
				files: [{ commitHash: "stash", file: changedFile, source: "Tracked" }],
			},
		});
		render(
			<StashInspectionDialog
				onClose={vi.fn()}
				repositoryId="repo"
				stash={stash}
			/>,
		);
		if (hasFiles) expect(screen.getByText("Includes untracked")).toBeVisible();
		else expect(screen.queryByText("Includes untracked")).toBeNull();
	});
	it("keeps an inspection failure retryable without closing the stash", async () => {
		const user = userEvent.setup();
		inspect.mockReturnValue({
			retry,
			state: { message: "Pack object unavailable", status: "error" },
		});
		render(
			<StashInspectionDialog
				onClose={vi.fn()}
				repositoryId="repo"
				stash={stash}
			/>,
		);

		expect(screen.getByRole("alert")).toHaveTextContent(
			"Pack object unavailable",
		);
		await user.click(screen.getByRole("button", { name: "Retry" }));
		expect(retry).toHaveBeenCalledOnce();
	});
});

function details() {
	return {
		author: "Tester",
		body: "",
		branches: [],
		changedFiles: [changedFile],
		date: 1,
		email: "test@example.com",
		hash: "stash-commit",
		hasLineStats: true,
		hasUnavailableObjects: false,
		message: "stash",
		parents: ["head", "index"],
		signatureKind: "None" as const,
		stats: { additions: 2, deletions: 1 },
		subject: "stash",
		tags: [],
	};
}
