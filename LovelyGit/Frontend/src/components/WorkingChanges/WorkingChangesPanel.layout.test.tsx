// @vitest-environment jsdom

import { render } from "@testing-library/react";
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
		"overflow-y-auto",
	);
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
