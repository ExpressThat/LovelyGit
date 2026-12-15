import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor } from "storybook/test";
import { CommitGraphView } from "@/components/CommitGraph/CommitGraphView";
import { resetCommitGraphSessionCacheForTests } from "@/components/CommitGraph/hooks/commitGraphSession";
import { setSetting } from "@/lib/settings/settingsStore";
import { graphPage } from "@/test/commitGraphPage";
import {
	sampleRepository,
	setHistorySource,
} from "../../.storybook/fixtureBridge";
import { expectFits, expectFocused, parentOf } from "../checks";
import { commit } from "../fixtures/commit";
import { graphResponse } from "../fixtures/graph";
import { withRepositories } from "../fixtures/withRepositories";

const meta = {
	title: "Commit graph/CommitGraphView",
	component: CommitGraphView,
	decorators: [withRepositories],
	async beforeEach() {
		resetCommitGraphSessionCacheForTests();
		await setSetting("CommitGraphRefsPanelOpen", false);
		return async () => {
			setHistorySource();
			resetCommitGraphSessionCacheForTests();
			await setSetting("CommitGraphRefsPanelOpen", true);
		};
	},
	parameters: {
		docs: {
			description: {
				component:
					"Browse a repository's virtual history. The selected hash highlights a commit. Tab to a divider to resize columns with arrow keys or press Enter to restore lane-based sizing. On very narrow screens scroll sideways to reach the author. Activate a row to open its details. When a request fails the loaded commits stay available. Tab to Retry and press Enter to continue from the same page. When a commit is missing, the graph keeps readable rows available. Retry starts at the latest commit to rebuild the graph after recovery. An empty history has no loading placeholders.",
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

export const RetryAfterTimeout: Story = {
	beforeEach() {
		let requests = 0;
		setHistorySource(() => {
			if (++requests === 1) throw new Error("The history request timed out.");
			if (requests === 2) throw new Error("The repository is still busy.");
			return graphResponse();
		});
	},
	render: (args) => (
		<div className="h-64 w-[300px]">
			<CommitGraphView {...args} />
		</div>
	),
	play: async ({ canvas, userEvent }) => {
		const error = await canvas.findByRole("alert");
		await expect(error).toHaveTextContent("The history request timed out.");
		const retry = canvas.getByRole("button", {
			name: "Retry loading commit history",
		});
		await expectFits(parentOf(retry));
		retry.focus();
		await userEvent.keyboard("{Enter}");
		await expect(await canvas.findByRole("alert")).toHaveTextContent(
			"still busy",
		);
		await expectFocused(retry);
		await userEvent.keyboard("{Enter}");
		await expect(
			await canvas.findByRole("button", {
				name: /Restore keyboard navigation/,
			}),
		).toBeVisible();
		await expectFocused(canvas.getByRole("region", { name: "Commit history" }));
		await expect(canvas.queryByRole("alert")).toBeNull();
	},
};

export const InterruptedPage: Story = {
	globals: { theme: "Midnight" },
	beforeEach() {
		let requests = 0;
		setHistorySource(() => {
			if (++requests === 1) return graphPage(0, 1, true);
			if (requests === 2) throw new Error("Connection interrupted.");
			return graphPage(1, 1, false);
		});
	},
	play: async ({ canvas, userEvent, args }) => {
		await expect(await canvas.findByRole("alert")).toHaveTextContent(
			"Couldn’t load more commits",
		);
		const first = canvas.getByRole("button", { name: /Commit 0/ });
		await userEvent.click(first);
		await expect(args.onSelectCommit).toHaveBeenCalledOnce();
		await userEvent.click(
			canvas.getByRole("button", { name: "Retry loading commit history" }),
		);
		await expect(
			await canvas.findByRole("button", { name: /Commit 1/ }),
		).toBeVisible();
		await expect(first).toBeVisible();
		await expect(canvas.queryByRole("alert")).toBeNull();
	},
};

export const EmptyRepository: Story = {
	beforeEach() {
		setHistorySource(() => graphPage(0, 0, false));
	},
	play: async ({ canvas }) => {
		await expect(await canvas.findByText(/No commits yet/)).toBeVisible();
		const region = canvas.getByRole("region", { name: "Commit history" });
		await expect(region.scrollHeight).toBe(region.clientHeight);
		await expect(canvas.queryByText("Loading")).toBeNull();
		await expect(canvas.queryByRole("alert")).toBeNull();
	},
};

export const IncompleteHistory: Story = {
	globals: { theme: "Midnight" },
	beforeEach() {
		let available = false;
		setHistorySource(() => {
			if (available) return graphPage(0, 2, false);
			available = true;
			return {
				...graphPage(0, 1, false),
				unavailableCommitHash: "abcd".repeat(10),
			};
		});
	},
	play: async ({ canvas, userEvent, args }) => {
		const alert = await canvas.findByRole("alert");
		await expect(alert).toHaveTextContent("History is incomplete");
		await expect(alert).toHaveTextContent("abcdabcdabcd");
		await userEvent.click(
			await canvas.findByRole("button", { name: /Commit 0/ }),
		);
		await expect(args.onSelectCommit).toHaveBeenCalledOnce();
		const retry = canvas.getByRole("button", {
			name: "Retry loading commit history",
		});
		retry.focus();
		await userEvent.keyboard("{Enter}");
		await expect(
			await canvas.findByRole("button", { name: /Commit 1/ }),
		).toBeVisible();
		await expect(canvas.queryByRole("alert")).toBeNull();
		await expectFocused(canvas.getByRole("region", { name: "Commit history" }));
	},
};
