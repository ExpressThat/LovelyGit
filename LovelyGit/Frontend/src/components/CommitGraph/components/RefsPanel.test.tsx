// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, it, vi } from "vitest";
import { RefsPanel } from "./RefsPanel";

vi.mock("@/lib/commands", () => ({
	sendRequestWithResponse: vi.fn(async () => ({})),
	sendRequestWithoutResponse: vi.fn(),
}));

it("keeps keyboard focus after clearing and toggling the refs panel", async () => {
	const user = userEvent.setup();
	render(
		<RefsPanel
			branchMutationBusy={false}
			branchRemoteName={null}
			currentBranchName={null}
			onIntegrateBranch={vi.fn()}
			onBranchAction={vi.fn()}
			onCreateBranchFromTag={vi.fn()}
			onSelectCommit={vi.fn()}
			onTagAction={vi.fn()}
			remotePrefixes={[]}
			refRowsByHash={new Map()}
			repositoryRefs={null}
			rows={[]}
			tagMutationBusy={false}
			tagRemoteName={null}
			worktreeController={{
				busyPath: null,
				chooseDestination: vi.fn(),
				create: vi.fn(),
				createBranchName: null,
				lockTarget: null,
				manage: vi.fn(),
				mutate: vi.fn(),
				removeTarget: null,
				dialogError: null,
				removalError: null,
				removalTabId: null,
				setCreateBranchName: vi.fn(),
				setLockTarget: vi.fn(),
				setRemoveTarget: vi.fn(),
			}}
		/>,
	);
	const filter = screen.getByRole("textbox", { name: "Filter refs" });
	expect(filter).not.toHaveFocus();
	await user.type(filter, "unknown");
	await user.tab();
	expect(
		screen.getByRole("button", { name: "Clear ref filter" }),
	).toHaveFocus();
	await user.keyboard("{Enter}");
	expect(filter).toHaveValue("");
	expect(filter).toHaveFocus();
	await user.tab({ shift: true });
	expect(screen.getByRole("button", { name: "Hide refs panel" })).toHaveFocus();
	await user.keyboard("{Enter}");
	expect(
		await screen.findByRole("button", { name: "Show refs panel" }),
	).toHaveFocus();
	expect(screen.queryByRole("textbox")).toBeNull();
	await user.keyboard("{Enter}");
	expect(
		await screen.findByRole("button", { name: "Hide refs panel" }),
	).toHaveFocus();
	expect(screen.getByRole("textbox", { name: "Filter refs" })).toHaveValue("");
});
