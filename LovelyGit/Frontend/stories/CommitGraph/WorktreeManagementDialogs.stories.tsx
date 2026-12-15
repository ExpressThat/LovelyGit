import type { Meta, StoryObj } from "@storybook/react-vite";
import { useState } from "react";
import { expect, fn, waitFor, within } from "storybook/test";
import { WorktreeManagementDialogs } from "@/components/CommitGraph/components/WorktreeManagementDialogs";
import { WorktreeRow } from "@/components/CommitGraph/components/WorktreeSection";
import { useWorktreeMutations } from "@/components/CommitGraph/hooks/useWorktreeMutations";
import { getCommitDraft } from "@/lib/commitDrafts";
import {
	RepositoryProvider,
	useRepositoryContext,
} from "@/lib/repositoryContext";
import { resetToastsForTests } from "@/lib/toast";
import { sampleRepository } from "../../.storybook/fixtureBridge";
import {
	expectFocused,
	expectFullyVisible,
	expectOverlayCleanup,
} from "../checks";
import { repositoryRefs } from "../fixtures/commit";
import { unsentDraft } from "../fixtures/unsentDraft";
import { worktree, worktreeController } from "../fixtures/worktree";

function Lifecycle({ refs }: { refs: typeof repositoryRefs | null }) {
	const { isLoadingRepositories, repositories } = useRepositoryContext();
	const [removed, setRemoved] = useState(false);
	const controller = useWorktreeMutations({
		repositoryId: "269c12f6-ad26-433e-ab95-9ff365011873",
		onRepositoryChanged: fn(),
		onWorktreeLockChanged: fn(),
		onWorktreeRemoved: () => setRemoved(true),
	});
	if (isLoadingRepositories) return <p role="status">Reading worktrees…</p>;
	return (
		<div className="max-w-md bg-sidebar p-2 text-sidebar-foreground">
			{removed ? (
				<p role="status">Worktree removed</p>
			) : (
				<WorktreeRow controller={controller} worktree={worktree} />
			)}
			<p>{repositories.length} saved tabs</p>
			<WorktreeManagementDialogs
				controller={controller}
				repositoryRefs={refs}
			/>
		</div>
	);
}

const meta = {
	title: "Worktrees/WorktreeManagementDialogs",
	component: WorktreeManagementDialogs,
	args: {
		controller: worktreeController(),
		repositoryRefs: { ...repositoryRefs, worktrees: [worktree] },
	},
	render: (args) => (
		<RepositoryProvider>
			<Lifecycle refs={args.repositoryRefs} />
		</RepositoryProvider>
	),
	parameters: {
		docs: {
			description: {
				component:
					"Connects the worktree controller to lazy creation, locking and removal dialogs. Right-click the row to review a removal. Escape keeps the tab. The isolated bridge simulates Git rejecting a dirty folder until the user separately confirms force. The retry verifies that only a successful operation removes the saved tab and its draft.",
			},
		},
	},
} satisfies Meta<typeof WorktreeManagementDialogs>;
export default meta;
type Story = StoryObj<typeof meta>;

export const KeepOrRetry: Story = {
	beforeEach: () => {
		const release = unsentDraft();
		return () => {
			release();
			resetToastsForTests();
		};
	},
	play: async ({ canvas, canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		const row = await canvas.findByRole("button", {
			name: /review worktree at/,
		});
		async function open() {
			await userEvent.pointer({ target: row, keys: "[MouseRight]" });
			await userEvent.click(
				await body.findByRole("menuitem", { name: /Remove worktree/ }),
			);
			const dialog = await body.findByRole("alertdialog");
			await expectFullyVisible(dialog);
			await expectFocused(body.getByRole("button", { name: "Keep worktree" }));
			return within(dialog);
		}
		await open();
		await userEvent.keyboard("{Escape}");
		await waitFor(() =>
			expect(body.queryByRole("alertdialog")).not.toBeInTheDocument(),
		);
		await expectOverlayCleanup(canvasElement);
		await expectFocused(row);
		await expect(getCommitDraft(sampleRepository.id).normal.title).toBe(
			"Check tide marks",
		);
		const dialog = await open();
		await userEvent.click(
			dialog.getByRole("checkbox", { name: /Discard unsent/ }),
		);
		await userEvent.click(
			dialog.getByRole("button", { name: "Remove worktree" }),
		);
		await expect(await dialog.findByRole("alert")).toHaveTextContent(
			"The worktree contains changes.",
		);
		await expect(getCommitDraft(sampleRepository.id).normal.title).toBe(
			"Check tide marks",
		);
		await expect(
			dialog.getByRole("button", { name: "Remove worktree" }),
		).toBeEnabled();
		await userEvent.click(
			dialog.getByRole("checkbox", { name: /Force remove/ }),
		);
		await userEvent.click(
			dialog.getByRole("button", { name: "Force remove worktree" }),
		);
		await expect(await canvas.findByText("Worktree removed")).toBeVisible();
		await expect(canvas.getByText("0 saved tabs")).toBeVisible();
		await expect(getCommitDraft(sampleRepository.id).normal.title).toBe("");
		await expect(row).not.toBeInTheDocument();
	},
};
