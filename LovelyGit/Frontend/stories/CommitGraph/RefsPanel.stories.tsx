import type { Meta, StoryObj } from "@storybook/react-vite";
import type { ComponentProps } from "react";
import { expect, fn, waitFor, within } from "storybook/test";
import { RefsPanel } from "@/components/CommitGraph/components/RefsPanel";
import { useRepositoryRefs } from "@/components/CommitGraph/hooks/useRepositoryRefs";
import { InitializeRepositoryDialog } from "@/components/NewTab/InitializeRepositoryDialog";
import { useRepositoryContext } from "@/lib/repositoryContext";
import {
	invalidateRepositoryRefs,
	setCachedRepositoryRefs,
} from "@/lib/repositoryRefsCache";
import { setSetting } from "@/lib/settings/settingsStore";
import { sampleRepository } from "../../.storybook/fixtureBridge";
import { expectFocused, expectPointerTarget } from "../checks";
import { repositoryRefs } from "../fixtures/commit";
import { withRepositories } from "../fixtures/withRepositories";
import { primaryWorktree, worktreeController } from "../fixtures/worktree";

const meta = {
	title: "Commit graph/RefsPanel",
	component: RefsPanel,
	decorators: [withRepositories],
	parameters: {
		docs: {
			description: {
				component:
					"Lists branches, tags and worktrees for the current checkout. Clearing the filter returns focus to the search field. Use Enter to collapse or reopen the sidebar and the arrow keys on its resize handle to change the width. Recreated folders load fresh refs immediately.",
			},
		},
	},
	args: {
		branchMutationBusy: false,
		branchRemoteName: null,
		currentBranchName: "main",
		onIntegrateBranch: fn(),
		onBranchAction: fn(),
		onCreateBranchFromTag: fn(),
		onSelectCommit: fn(),
		onTagAction: fn(),
		remotePrefixes: [],
		refRowsByHash: new Map(),
		repositoryRefs,
		rows: [],
		tagMutationBusy: false,
		tagRemoteName: null,
		worktreeController: worktreeController(),
	},
	render: (args) => (
		<div className="flex h-[480px]">
			<RefsPanel {...args} />
		</div>
	),
} satisfies Meta<typeof RefsPanel>;
export default meta;
type Story = StoryObj<typeof meta>;

export const FilterAndRestore: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const search = canvas.getByRole("textbox", { name: "Filter refs" });
		await userEvent.type(search, "no-such-branch");
		await expect(canvas.getByText("No refs match this filter.")).toBeVisible();
		const clear = canvas.getByRole("button", { name: "Clear ref filter" });
		const hide = canvas.getByRole("button", { name: "Hide refs panel" });
		await expectPointerTarget(clear);
		await expectPointerTarget(hide);
		await userEvent.click(clear);
		await expectFocused(search);
		await expect(search).toHaveValue("");
		await expect(canvas.getByText("main")).toBeVisible();
		await userEvent.click(hide);
		await expectFocused(
			await canvas.findByRole("button", { name: "Show refs panel" }),
		);
		await userEvent.keyboard("{Enter}");
		await expectFocused(
			await canvas.findByRole("button", { name: "Hide refs panel" }),
		);
		await expect(
			await canvas.findByRole("textbox", { name: "Filter refs" }),
		).toBeVisible();
		await expect(args.onBranchAction).not.toHaveBeenCalled();
	},
};

function SavedFolder(props: ComponentProps<typeof RefsPanel>) {
	const { currentRepositoryId, repositories } = useRepositoryContext();
	const { refs } = useRepositoryRefs(currentRepositoryId, 0);
	return (
		<>
			<output aria-label="Saved folders">{repositories.length}</output>
			{currentRepositoryId ? (
				<div className="flex h-[480px]">
					<RefsPanel {...props} repositoryRefs={refs} />
				</div>
			) : (
				<InitializeRepositoryDialog />
			)}
		</>
	);
}

export const RecreatedFolder: Story = {
	beforeEach: async () => {
		await setSetting("CurrentGitRepositoryId", null);
		setCachedRepositoryRefs(sampleRepository.id, {
			...repositoryRefs,
			currentBranchName: "gone",
			refs: [
				{
					kind: "Local",
					commitHash: "1".repeat(40),
					name: "gone",
					remoteUrl: null,
				},
			],
		});
		return () => invalidateRepositoryRefs(sampleRepository.id);
	},
	render: (args) => <SavedFolder {...args} />,
	play: async ({ canvas, canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		const saved = canvas.getByRole("status", { name: "Saved folders" });
		await waitFor(() => expect(saved).toHaveTextContent("1"));
		await userEvent.click(
			canvas.getByRole("button", { name: "New Repository" }),
		);
		const dialog = within(
			await body.findByRole("dialog", { name: "Create a repository" }),
		);
		await userEvent.type(
			dialog.getByRole("textbox", { name: "Repository name" }),
			"Harbor",
		);
		await userEvent.type(
			dialog.getByRole("textbox", { name: "Location" }),
			"Z:/Work",
		);
		await userEvent.click(
			dialog.getByRole("button", { name: "Create and open" }),
		);
		await expect(await canvas.findByText("main")).toBeVisible();
		await expect(canvas.queryByText("gone")).not.toBeInTheDocument();
		await expect(saved).toHaveTextContent("1");
	},
};

export const CreateBesideResizeHandle: Story = {
	args: {
		repositoryRefs: {
			...repositoryRefs,
			worktrees: [{ ...primaryWorktree, isCurrent: true, branchName: "main" }],
		},
	},
	play: async ({ args, canvas, userEvent }) => {
		const create = await canvas.findByRole("button", {
			name: "Create worktree",
		});
		const resize = canvas.getByRole("button", { name: "Resize refs panel" });
		const toggle = canvas.getByRole("button", { name: "Worktrees" });
		await expectPointerTarget(create);
		const list = await canvas.findByRole("button", {
			name: /main worktree at/,
		});
		await expectPointerTarget(list);
		await expect(list.getBoundingClientRect().right).toBeLessThanOrEqual(
			resize.getBoundingClientRect().left,
		);
		await expect(create.getBoundingClientRect().width).toBeGreaterThanOrEqual(
			24,
		);
		await expect(create.getBoundingClientRect().height).toBeGreaterThanOrEqual(
			24,
		);
		await expect(create.getBoundingClientRect().right).toBeLessThanOrEqual(
			resize.getBoundingClientRect().left,
		);
		await userEvent.click(create);
		await expect(
			args.worktreeController.setCreateBranchName,
		).toHaveBeenCalledWith("");
		await expect(toggle).toHaveAttribute("aria-expanded", "true");
		await userEvent.click(toggle);
		await expect(toggle).toHaveAttribute("aria-expanded", "false");
		await expectPointerTarget(create);
		await expect(args.worktreeController.manage).not.toHaveBeenCalled();
	},
};
