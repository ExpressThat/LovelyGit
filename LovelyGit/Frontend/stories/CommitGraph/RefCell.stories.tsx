import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor, within } from "storybook/test";
import { RefCell } from "@/components/CommitGraph/components/RefCell";
import { RefGroupPill } from "@/components/CommitGraph/components/RefGroupPill";
import {
	expectFits,
	expectFocused,
	expectFullyVisible,
	parentOf,
} from "../checks";
import { branch, mergeRow } from "../fixtures/graph";

const meta = {
	title: "Commit graph/RefCell",
	component: RefCell,
	subcomponents: { RefGroupPill },
	parameters: {
		docs: {
			description: {
				component:
					"Groups refs by name and keeps the extra count beside the primary pill. Each RefGroupPill truncates its label inside the available width and preserves its complete name in the title. Hover or focus the primary group to review the other refs. Escape dismisses the preview. A single ref has no preview.",
			},
		},
	},
	args: {
		row: mergeRow,
		currentBranchName: branch,
		remotePrefixes: [],
		branchMutationBusy: false,
		branchRemoteName: null,
		tagMutationBusy: false,
		tagRemoteName: null,
		onBranchAction: fn(),
		onCreateBranchFromTag: fn(),
		onIntegrateBranch: fn(),
		onTagAction: fn(),
	},
	render: (args) => (
		<div className="h-6 w-[91px]">
			<RefCell {...args} />
		</div>
	),
} satisfies Meta<typeof RefCell>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Grouped: Story = {
	play: async ({ canvas, canvasElement, userEvent }) => {
		const trigger = canvas.getByRole("button", {
			name: /Show all 3 reference groups/,
		});
		const count = canvas.getByTitle("2 additional reference groups");
		await expectFits(parentOf(count));
		await expectFits(trigger);
		await expect(
			canvas.getByTitle(branch).getBoundingClientRect().right,
		).toBeLessThan(count.getBoundingClientRect().left);
		const page = within(canvasElement.ownerDocument.body);
		trigger.focus();
		await expectFocused(trigger);
		await expectFullyVisible(await page.findByTitle("release-2"));
		await userEvent.keyboard("{Escape}");
		await waitFor(() => expect(page.queryByTitle("release-2")).toBeNull());
		await expectFocused(trigger);
	},
};

export const Single: Story = {
	args: {
		row: {
			...mergeRow,
			commit: { ...mergeRow.commit, refs: mergeRow.commit.refs.slice(0, 1) },
		},
	},
	play: async ({ canvas }) => {
		const pill = canvas.getByTitle(branch);
		await expectFits(parentOf(pill));
		await expect(pill).toHaveTextContent(branch);
		await expect(canvas.queryByRole("button")).toBeNull();
	},
};
