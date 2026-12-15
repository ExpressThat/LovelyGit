import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { WorktreeSection } from "@/components/CommitGraph/components/WorktreeSection";
import { useRepositoryRefs } from "@/components/CommitGraph/hooks/useRepositoryRefs";
import {
	liveWorktreeId,
	seedLiveWorktrees,
	setLiveWorktrees,
} from "../../.storybook/fixtureBridge";
import { expectFits, expectFocused } from "../checks";
import {
	primaryWorktree,
	worktree,
	worktreeController,
} from "../fixtures/worktree";

const current = { ...worktree, isCurrent: true };

const meta = {
	title: "Worktrees/WorktreeSection",
	component: WorktreeSection,
	args: {
		query: "",
		controller: worktreeController(),
		worktrees: [current, primaryWorktree],
	},
	render: (args) => (
		<div className="w-60 bg-sidebar p-2 text-sidebar-foreground">
			<WorktreeSection {...args} />
		</div>
	),
	parameters: {
		docs: {
			description: {
				component:
					"Primary identifies the original checkout, even when another row is current. Long paths keep the folder name visible. Hover for the full path. Tab to a row and press Enter or Space to open it. Pointer users double-click. Search for Primary to find it regardless of the branch name. The current row stays selected while an operation is pending.",
			},
		},
	},
} satisfies Meta<typeof WorktreeSection>;

export default meta;
type Story = StoryObj<typeof meta>;

export const ReturnToPrimary: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const active = canvas.getByRole("button", { name: /review worktree/ });
		const primary = canvas.getByRole("button", {
			name: /trunk worktree.*Primary/,
		});
		await expect(active).toHaveAttribute("aria-current", "true");
		await expect(primary).not.toHaveAttribute("aria-current");
		await expect(primary).toHaveTextContent("Primary");
		const path = canvas.getByText(primaryWorktree.path);
		const tail = path.ownerDocument.createRange();
		const text = path.firstChild;
		if (!text) throw new Error("Missing primary path");
		tail.setStart(text, primaryWorktree.path.lastIndexOf("/") + 1);
		tail.setEnd(text, primaryWorktree.path.length);
		const bounds = primary.getBoundingClientRect();
		await expect(tail.getBoundingClientRect().left).toBeGreaterThanOrEqual(
			bounds.left,
		);
		await expect(tail.getBoundingClientRect().right).toBeLessThanOrEqual(
			bounds.right,
		);
		await expectFits(primary);
		active.focus();
		await userEvent.keyboard("{Enter}");
		await expect(args.controller.manage).not.toHaveBeenCalled();
		await userEvent.tab();
		await expectFocused(primary);
		await userEvent.keyboard("{Enter}");
		await expect(args.controller.manage).toHaveBeenCalledWith(
			"Open",
			primaryWorktree,
		);
		await expect(args.controller.manage).toHaveBeenCalledTimes(1);
	},
};

export const FilteredAndBusy: Story = {
	globals: { theme: "Midnight" },
	args: {
		query: "primary",
		controller: { ...worktreeController(), busyPath: current.path },
	},
	play: async ({ canvas, userEvent, args }) => {
		await expect(
			canvas.queryByRole("button", { name: /review worktree/ }),
		).toBeNull();
		const primary = canvas.getByRole("button", { name: /Primary worktree/ });
		await expectFits(primary);
		await userEvent.dblClick(primary);
		await userEvent.keyboard(" ");
		await expect(args.controller.manage).not.toHaveBeenCalled();
		await expect(
			canvas.getByRole("button", { name: "Create worktree" }),
		).toBeDisabled();
	},
};

export const LiveRepair: Story = {
	parameters: {
		docs: {
			description: {
				story:
					"Repairing a sibling checkout adds its row without moving keyboard focus. A lock remains visible and accessible even if its note is unreadable. When the note changes, the same row announces the updated reason in its accessible name.",
			},
		},
	},
	beforeEach: () => seedLiveWorktrees([current]),
	render: function LiveWorktrees(args) {
		const { refs } = useRepositoryRefs(liveWorktreeId, 0);
		return (
			<div className="w-60 bg-sidebar p-2 text-sidebar-foreground">
				<WorktreeSection {...args} worktrees={refs?.worktrees ?? []} />
			</div>
		);
	},
	play: async ({ canvas, userEvent }) => {
		const active = await canvas.findByRole("button", {
			name: /review worktree/,
		});
		active.focus();
		const sibling = {
			...worktree,
			branchName: "portable",
			path: "Z:/Portable",
			isLocked: true,
		};
		setLiveWorktrees([
			current,
			{ ...sibling, lockReason: "Lock reason unavailable" },
		]);
		const locked = await canvas.findByRole("button", {
			name: /portable worktree.*Lock reason unavailable/,
		});
		await expectFocused(active);
		await userEvent.tab();
		await expectFocused(locked);
		setLiveWorktrees([current, { ...sibling, lockReason: "Offline drive" }]);
		const repaired = await canvas.findByRole("button", {
			name: /Locked: Offline drive/,
		});
		await expect(repaired).toBe(locked);
		await expectFocused(repaired);
		await expectFits(repaired);
		await expect(active).toHaveAttribute("aria-current", "true");
	},
};
