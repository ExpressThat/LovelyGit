import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { RefsAccordionPane } from "@/components/CommitGraph/components/RefsAccordionPane";
import { expectFocused, expectPointerTarget } from "../checks";

const meta = {
	title: "Commit graph/RefsAccordionPane",
	component: RefsAccordionPane,
	args: {
		id: "Worktrees",
		count: 1,
		isOpen: true,
		weight: 1,
		onToggle: fn(),
		onCreateWorktree: fn(),
		children: "Primary checkout",
	},
	parameters: {
		docs: {
			description: {
				component:
					"The heading opens or closes its own list. Create worktree stays available when the list is collapsed. The right margin keeps both actions and the scrollbar clear of the panel resize handle. Use Tab to reach the separate controls, then Enter or Space to activate them.",
			},
		},
	},
	render: (args) => (
		<div className="flex h-56 w-[208px] flex-col bg-sidebar text-sidebar-foreground">
			<RefsAccordionPane {...args} />
		</div>
	),
} satisfies Meta<typeof RefsAccordionPane>;
export default meta;
type Story = StoryObj<typeof meta>;
export const Open: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const toggle = canvas.getByRole("button", { name: "Worktrees" });
		const create = canvas.getByRole("button", { name: "Create worktree" });
		await expectPointerTarget(create);
		toggle.focus();
		await userEvent.tab();
		await expectFocused(create);
		await userEvent.keyboard("{Enter}");
		await expect(args.onCreateWorktree).toHaveBeenCalledOnce();
		await expect(args.onToggle).not.toHaveBeenCalled();
	},
};
export const Collapsed: Story = {
	args: { isOpen: false },
	play: async ({ canvas, userEvent, args }) => {
		await expect(canvas.queryByText("Primary checkout")).toBeNull();
		await userEvent.click(
			canvas.getByRole("button", { name: "Create worktree" }),
		);
		await expect(args.onCreateWorktree).toHaveBeenCalledOnce();
		await expect(args.onToggle).not.toHaveBeenCalled();
	},
};
export const Branches: Story = {
	args: { onCreateWorktree: undefined, id: "Branches", children: "main" },
	play: async ({ args, canvas, userEvent }) => {
		await expect(
			canvas.queryByRole("button", { name: "Create worktree" }),
		).toBeNull();
		await userEvent.click(canvas.getByRole("button", { name: "Branches" }));
		await expect(args.onToggle).toHaveBeenCalledOnce();
	},
};
