// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import type { ComponentProps, ReactNode } from "react";
import { describe, expect, it, vi } from "vitest";
import type { CommitGraphRow } from "@/generated/types";
import { CommitRow } from "./CommitRow";

vi.mock("../hooks/useCommitDetailsPrefetch", () => ({
	useCommitDetailsPrefetch: () => ({
		cancel: vi.fn(),
		start: vi.fn(),
	}),
}));

vi.mock("./CommitContextMenu", () => ({
	CommitContextMenu: ({ children }: { children: ReactNode }) => children,
}));

describe("CommitRow", () => {
	it("keeps grouped-ref controls outside the commit selection button", () => {
		const onSelect = vi.fn();
		const { container } = renderRow(onSelect);

		const refTrigger = screen.getByRole("button", {
			name: /Show all 2 reference groups/,
		});
		const commitTrigger = screen.getByRole("button", {
			name: /Grouped references/,
		});

		expect(commitTrigger.contains(refTrigger)).toBe(false);
		expect(
			container.querySelector("button [role='button'], button button"),
		).toBeNull();

		fireEvent.click(commitTrigger);
		expect(onSelect).toHaveBeenCalledOnce();
	});
});

function renderRow(onSelect: ComponentProps<typeof CommitRow>["onSelect"]) {
	return render(
		<CommitRow
			archiveBusy={false}
			branchMutationBusy={false}
			branchRemoteName="origin"
			comparison={{
				base: null,
				compare: vi.fn(),
				setBase: vi.fn(),
				setTarget: vi.fn(),
				target: null,
			}}
			copyPatchBusy={false}
			currentBranchName="main"
			graph={{ contentWidth: 80, scrollLeft: 0 }}
			isHead
			isOperationSelected={false}
			isSelected={false}
			onBranchAction={vi.fn()}
			onCheckoutCommit={vi.fn()}
			onCherryPick={vi.fn()}
			onCopyPatch={vi.fn()}
			onCreateBranch={vi.fn()}
			onCreateBranchFromTag={vi.fn()}
			onCreateTag={vi.fn()}
			onIntegrateBranch={vi.fn()}
			onInteractiveRebase={vi.fn()}
			onReset={vi.fn()}
			onRevert={vi.fn()}
			onSaveArchive={vi.fn()}
			onSavePatch={vi.fn()}
			onSelect={onSelect}
			onStartBisect={vi.fn()}
			onTagAction={vi.fn()}
			operationIncludesHead={false}
			operationSelectionCount={1}
			remotePrefixes={["origin"]}
			repositoryId="repository"
			row={row()}
			rowIndex={0}
			savePatchBusy={false}
			tagMutationBusy={false}
			tagRemoteName="origin"
			templateColumns="150px 120px minmax(0, 1fr) 90px 160px"
		/>,
	);
}

function row(): CommitGraphRow {
	return {
		activeLanesAbove: [],
		activeLanesBelow: [],
		colorIndex: 0,
		commit: {
			author: "Test Author",
			date: 0,
			email: "test@example.invalid",
			hash: "0123456789abcdef0123456789abcdef01234567",
			message: "Grouped references",
			refs: [
				{ kind: "Local", name: "main", remoteUrl: null },
				{ kind: "Local", name: "feature/demo", remoteUrl: null },
			],
			signatureKind: "None",
			stats: null,
		},
		edgesAbove: [],
		edgesBelow: [],
		isBranchTip: true,
		isMergeCommit: false,
		lane: 0,
		laneColorsAbove: [],
		laneColorsBelow: [],
		rowIndex: 0,
	};
}
