import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor } from "storybook/test";
import { CommitGraphView } from "@/components/CommitGraph/CommitGraphView";
import { setSetting } from "@/lib/settings/settingsStore";
import { sampleRepository } from "../../.storybook/fixtureBridge";
import { expectFits, expectFocused, parentOf } from "../checks";
import { commit } from "../fixtures/commit";
import { withRepositories } from "../fixtures/withRepositories";

const meta = {
	title: "Commit graph/CommitGraphView",
	component: CommitGraphView,
	decorators: [withRepositories],
	async beforeEach() {
		await setSetting("CommitGraphRefsPanelOpen", false);
		return async () => {
			await setSetting("CommitGraphRefsPanelOpen", true);
		};
	},
	parameters: {
		docs: {
			description: {
				component:
					"Browse a repository's virtual history. The selected hash highlights a commit. Tab to a divider to resize columns with arrow keys or press Enter to restore lane-based sizing. On very narrow screens scroll sideways to reach the author. Activate a row to open its details.",
			},
		},
	},
	args: {
		onOpenWorkingChanges: fn(),
		onRepositoryChanged: fn(),
		onSelectCommit: fn(),
		repositoryId: sampleRepository.id,
		selectedCommitHash: null,
	},
	render: (args) => (
		<div className="h-64 w-[640px] max-w-full">
			<CommitGraphView {...args} />
		</div>
	),
} satisfies Meta<typeof CommitGraphView>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Compact: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const row = await canvas.findByRole("button", {
			name: /Restore keyboard navigation/,
		});
		const hash = canvas.getByText(commit.hash.slice(0, 7));
		await expectFits(parentOf(hash));
		const graph = canvas.getByRole("button", { name: "Resize Graph column" });
		const width = () => parentOf(graph).offsetWidth;
		const header = parentOf(parentOf(graph));
		const checkAlignment = async () => {
			await expect(
				getComputedStyle(header).gridTemplateColumns.split(" ").slice(0, 4),
			).toEqual(
				getComputedStyle(parentOf(row))
					.gridTemplateColumns.split(" ")
					.slice(0, 4),
			);
		};
		await waitFor(() => expect(width()).toBe(74));
		graph.focus();
		await userEvent.keyboard("{ArrowRight}");
		await expectFocused(graph);
		await expect(width()).toBe(86);
		await checkAlignment();
		await userEvent.keyboard("{Enter}");
		await expect(width()).toBe(74);
		await checkAlignment();
		await userEvent.click(row);
		await expect(args.onSelectCommit).toHaveBeenCalledWith(
			expect.objectContaining({
				commit: expect.objectContaining({ hash: commit.hash }),
			}),
		);
	},
};

export const Narrow: Story = {
	globals: { theme: "Midnight" },
	render: (args) => (
		<div className="h-56 w-80">
			<CommitGraphView {...args} />
		</div>
	),
	play: async ({ canvas }) => {
		const row = await canvas.findByRole("button", {
			name: /Restore keyboard navigation/,
		});
		const divider = canvas.getByRole("button", { name: "Resize Hash column" });
		divider.focus();
		await expectFocused(divider);
		const scroller = divider.closest<HTMLElement>(".overflow-x-auto");
		await waitFor(() => expect(scroller?.scrollLeft).toBeGreaterThan(0));
		await expect(row).toHaveTextContent(commit.author);
		await expectFits(parentOf(canvas.getByText(commit.hash.slice(0, 7))));
	},
};
