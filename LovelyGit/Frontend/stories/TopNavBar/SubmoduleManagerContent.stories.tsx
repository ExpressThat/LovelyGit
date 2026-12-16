import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, within } from "storybook/test";
import { SubmoduleManagerContent } from "@/components/TopNavBar/components/SubmoduleManagerContent";
import { Dialog } from "@/components/ui/dialog";
import { moduleRow, showSubmodules } from "../../.storybook/submoduleFixture";
import { expectFits, expectFullyVisible } from "../checks";

const meta = {
	title: "Submodules/Panel",
	component: SubmoduleManagerContent,
	args: { repositoryId: "submodules-panel" },
	render: (args) => (
		<Dialog open>
			<SubmoduleManagerContent {...args} />
		</Dialog>
	),
	parameters: {
		docs: {
			description: {
				component:
					"Reads the active repository and filters the virtualized rows. Refresh retries the read after a disconnected drive or a successful Git operation whose result could not be loaded. Stale actions disappear until the list is verified. Tab moves from the search field to Refresh and then to row actions.",
			},
		},
	},
} satisfies Meta<typeof SubmoduleManagerContent>;
export default meta;
type Story = StoryObj<typeof meta>;
export const Reconnect: Story = {
	beforeEach: () =>
		showSubmodules("submodules-panel", {
			rows: [moduleRow],
			readFailure: "The drive is offline.",
		}),
	play: async ({ canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("dialog"));
		await expect(await body.findByRole("alert")).toHaveTextContent("offline");
		await expect(body.queryByRole("article")).toBeNull();
		await userEvent.click(body.getByRole("button", { name: "Refresh" }));
		await expect(
			await body.findByRole("article", { name: moduleRow.name }),
		).toBeVisible();
		await expect(body.queryByRole("alert")).toBeNull();
	},
};
export const CompletedBeforeDisconnect: Story = {
	globals: { theme: "Midnight" },
	beforeEach: () =>
		showSubmodules("submodules-panel", {
			rows: [moduleRow],
			afterActionFailure: "Drive offline.",
		}),
	play: async ({ canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("dialog"));
		await userEvent.click(await body.findByRole("button", { name: "Update" }));
		await expect(await body.findByRole("alert")).toHaveTextContent(
			/updated.*Drive offline/,
		);
		await expect(body.queryByRole("button", { name: "Update" })).toBeNull();
		await expectFits(body.getByRole("dialog"));
		await userEvent.click(body.getByRole("button", { name: "Refresh" }));
		await expect(
			await body.findByRole("button", { name: "Update" }),
		).toBeEnabled();
	},
};
export const Empty: Story = {
	beforeEach: () => showSubmodules("submodules-panel", { rows: [] }),
	play: async ({ canvasElement }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("dialog"));
		await expect(
			await body.findByText("No submodules are configured."),
		).toBeVisible();
		await expect(body.queryByRole("article")).toBeNull();
	},
};
export const Loading: Story = {
	beforeEach: () =>
		showSubmodules("submodules-panel", {
			rows: [],
			waitForRead: new Promise(() => {}),
		}),
	play: async ({ canvasElement }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("dialog"));
		await expect(body.getByRole("status")).toHaveTextContent(
			"Reading submodules",
		);
		await expect(body.getByRole("button", { name: "Refresh" })).toBeDisabled();
	},
};
export const LargeList: Story = {
	beforeEach: () =>
		showSubmodules("submodules-panel", {
			rows: Array.from({ length: 1000 }, (_, i) => ({
				...moduleRow,
				name: `module-${i}`,
				path: `modules/${i}`,
			})),
		}),
	play: async ({ canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("dialog"));
		const region = await body.findByRole("region", {
			name: "Configured submodules",
		});
		await expect(body.getAllByRole("article").length).toBeLessThan(20);
		await expect(region.scrollHeight).toBeGreaterThan(region.clientHeight);
		region.scrollTop = region.scrollHeight;
		await expect(
			await body.findByRole("article", { name: "module-999" }),
		).toBeVisible();
		await userEvent.type(body.getByRole("searchbox"), "modules/821");
		await expect(
			await body.findByRole("article", { name: "module-821" }),
		).toBeVisible();
		await expect(body.getAllByRole("article")).toHaveLength(1);
	},
};
