// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import { expect, it, vi } from "vitest";
import type {
	WorkingTreeChangedFile,
	WorkingTreeChangesResponse,
} from "@/generated/types";
import { WorkingChangesPanel } from "./WorkingChangesPanel";

vi.mock("@/lib/commands", async (importOriginal) => ({
	...(await importOriginal<typeof import("@/lib/commands")>()),
	sendRequestWithResponse: vi.fn(),
}));

it("keeps every section reachable when the panel is shorter than its minimum layout", () => {
	const { container } = render(
		<WorkingChangesPanel
			changes={response()}
			error={null}
			isLoading={false}
			onCommitSuccess={vi.fn()}
			onOpenFileBlame={vi.fn()}
			onOpenFileHistory={vi.fn()}
			onRefresh={vi.fn()}
			onSelectFile={vi.fn()}
			repositoryId="repo"
			totalCount={3}
		/>,
	);

	expect(container.querySelector("[data-working-changes-panel]")).toHaveClass(
		"gap-2",
		"overflow-y-auto",
		"p-2",
	);
});

it("keeps file sections out of the expanded commit composer", () => {
	const changes = response();
	changes.unmerged = [];
	const { container } = render(
		<WorkingChangesPanel
			changes={changes}
			error={null}
			isLoading={false}
			onCommitSuccess={vi.fn()}
			onOpenFileBlame={vi.fn()}
			onOpenFileHistory={vi.fn()}
			onRefresh={vi.fn()}
			onSelectFile={vi.fn()}
			repositoryId="repo"
			totalCount={2}
		/>,
	);

	fireEvent.click(
		screen.getByRole("button", { name: /Commit staged changes/ }),
	);
	expect(
		container.querySelector("[data-working-changes-list-region]"),
	).toHaveClass("min-h-[168px]", "overflow-hidden");
});

function response(): WorkingTreeChangesResponse {
	return {
		isComplete: true,
		staged: [file("Staged")],
		totalCount: 3,
		unmerged: [file("Unmerged")],
		unstaged: [file("Unstaged")],
		untracked: [],
	};
}

function file(group: WorkingTreeChangedFile["group"]) {
	return {
		additions: 1,
		deletions: 0,
		group,
		isBinary: false,
		oldPath: null,
		path: `${group}.txt`,
		status: "Modified",
	};
}
