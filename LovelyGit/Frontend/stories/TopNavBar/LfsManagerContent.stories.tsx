import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, within } from "storybook/test";
import { LfsManagerContent } from "@/components/TopNavBar/components/LfsManagerContent";
import { Dialog } from "@/components/ui/dialog";
import { showLfs } from "../../.storybook/lfsFixture";
import {
	expectFits,
	expectFocused,
	expectFullyVisible,
	expectZoomedDialogFits,
} from "../checks";

const id = "lfs-panel";
const meta = {
	title: "Git LFS/Panel",
	component: LfsManagerContent,
	args: { repositoryId: id },
	render: (args) => (
		<Dialog open>
			<LfsManagerContent {...args} />
		</Dialog>
	),
	parameters: {
		docs: {
			description: {
				component:
					"Reads repositoryId on open. Refresh retries a failed read without resending an edit. onBusyChange keeps the parent open while Git is working. Tab to the path field and press Enter to track a pattern. Filter the first 10,000 distinct patterns locally, then use a row’s named button to stop tracking it. The count, progress and failures are announced.",
			},
		},
	},
} satisfies Meta<typeof LfsManagerContent>;
export default meta;
type Story = StoryObj<typeof meta>;

export const EditPatterns: Story = {
	beforeEach: () => showLfs(id, { patterns: [], needsInstall: true }),
	play: async ({ canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		const panel = await body.findByRole("dialog");
		await expectFullyVisible(panel);
		await expectFits(panel);
		await expect(
			await body.findByText("No path patterns are tracked by Git LFS yet."),
		).toBeVisible();
		await userEvent.click(body.getByRole("button", { name: "Initialize" }));
		await expect(await body.findByText("Git LFS is ready")).toBeVisible();
		const input = body.getByLabelText("LFS path pattern");
		await userEvent.type(input, "Assets/**{Enter}");
		await expectFullyVisible(await body.findByText("Assets/**"));
		await expect(input).toHaveValue("");
		await userEvent.click(
			body.getByRole("button", {
				name: "Stop tracking Assets/** with Git LFS",
			}),
		);
		await expect(
			await body.findByText("No path patterns are tracked by Git LFS yet."),
		).toBeVisible();
	},
};
export const Reconnect: Story = {
	globals: { theme: "Midnight" },
	beforeEach: () =>
		showLfs(id, { patterns: ["*.mov"], readFailure: "The drive is offline." }),
	play: async ({ canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("dialog"));
		await expect(await body.findByRole("alert")).toHaveTextContent("offline");
		await expect(body.queryByRole("article")).toBeNull();
		await userEvent.click(body.getByRole("button", { name: "Refresh" }));
		await expectFullyVisible(await body.findByText("*.mov"));
		await expect(body.queryByRole("alert")).toBeNull();
	},
};
export const Loading: Story = {
	beforeEach: () => showLfs(id, { patterns: [], blockRead: true }),
	play: async ({ canvasElement }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("dialog"));
		await expect(body.getByRole("status")).toHaveTextContent("Reading Git LFS");
		await expect(body.getByRole("button", { name: "Refresh" })).toBeDisabled();
	},
};
export const Unavailable: Story = {
	beforeEach: () => showLfs(id, { patterns: ["*.wav"], unavailable: true }),
	play: async ({ canvasElement }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("dialog"));
		await expectFullyVisible(await body.findByText("*.wav"));
		await expect(
			body.getByRole("button", { name: "Stop tracking *.wav with Git LFS" }),
		).toBeDisabled();
		await expect(
			body.getByRole("button", { name: "Initialize" }),
		).toBeDisabled();
		await expect(body.getByRole("button", { name: "Refresh" })).toBeEnabled();
	},
};
export const LargeList: Story = {
	beforeEach: () =>
		showLfs(id, {
			patterns: Array.from({ length: 10_000 }, (_, i) => `Assets/${i}/**`),
		}),
	play: async ({ canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		const dialog = await body.findByRole("dialog");
		await expectFullyVisible(dialog);
		await expectZoomedDialogFits(dialog);
		const list = await body.findByRole("region", {
			name: "Tracked Git LFS patterns",
		});
		await expect(body.getAllByRole("article").length).toBeLessThan(20);
		await expect(list.scrollHeight).toBeGreaterThan(list.clientHeight);
		list.scrollTop = list.scrollHeight;
		await expect(await body.findByText("Assets/9999/**")).toBeVisible();
		const search = body.getByRole("searchbox", {
			name: "Filter tracked patterns",
		});
		await userEvent.type(search, "assets/724/");
		await expectFullyVisible(await body.findByText("Assets/724/**"));
		await expect(body.getAllByRole("article")).toHaveLength(1);
		await userEvent.type(search, "zzz");
		await expect(body.getByText("No matching patterns.")).toBeVisible();
		await userEvent.click(body.getByRole("button", { name: "Clear filter" }));
		await expectFocused(search);
		await expect(search).toHaveValue("");
		await expectFits(dialog);
	},
};
