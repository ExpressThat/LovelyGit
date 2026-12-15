import type { ComponentProps } from "react";
import { fn } from "storybook/test";
import type { WorkingChangesPanel } from "@/components/WorkingChanges/WorkingChangesPanel";
import { sampleRepository } from "../../.storybook/fixtureBridge";
export function workingPanel() {
	return {
		repositoryId: sampleRepository.id,
		totalCount: 1,
		changes: {
			staged: [
				{
					path: "map.txt",
					group: "Staged",
					status: "Modified",
					oldPath: null,
					additions: 1,
					deletions: 0,
					isBinary: false,
				},
			],
			unstaged: [],
			untracked: [],
			unmerged: [],
			isComplete: true,
			totalCount: 1,
		},
		error: null,
		isLoading: false,
		onCommitSuccess: fn(),
		onRefresh: fn(),
		onOpenFileBlame: fn(),
		onOpenFileHistory: fn(),
		onSelectFile: fn(),
	} satisfies ComponentProps<typeof WorkingChangesPanel>;
}
