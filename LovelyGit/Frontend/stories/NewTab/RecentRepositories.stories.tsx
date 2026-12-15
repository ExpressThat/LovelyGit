import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, waitFor, within } from "storybook/test";
import { RecentRepositories } from "@/components/NewTab/RecentRepositories";
import { getCommitDraft } from "@/lib/commitDrafts";
import { sampleRepository } from "../../.storybook/fixtureBridge";
import { expectOverlayCleanup } from "../checks";
import { unsentDraft } from "../fixtures/unsentDraft";
import { withRepositories } from "../fixtures/withRepositories";

const meta = {
	title: "New tab/RecentRepositories",
	component: RecentRepositories,
	decorators: [withRepositories],

	parameters: {
		docs: {
			description: {
				component:
					"Search the saved paths and display names. The live result count tracks the filter. An empty search result keeps the search field available. Right-click a row to review unsent drafts before removal.",
			},
		},
	},
} satisfies Meta<typeof RecentRepositories>;
export default meta;
type Story = StoryObj<typeof meta>;

export const FilterByPath: Story = {
	play: async ({ canvas, userEvent }) => {
		const field = await canvas.findByRole("textbox", {
			name: "Search repositories",
		});
		const list = within(
			canvas.getByRole("region", { name: "Recent repositories" }),
		);
		await userEvent.type(field, "unknown");
		await expect(list.getByRole("status")).toHaveTextContent("0 of 1");
		await expect(
			list.getByText("No repositories match this search."),
		).toBeVisible();
		await expect(list.queryByRole("button")).not.toBeInTheDocument();
		await userEvent.clear(field);
		await userEvent.type(field, "work");
		await expect(list.getByRole("status")).toHaveTextContent("1 of 1");
		await expect(list.getByRole("button", { name: /Harbor/ })).toBeVisible();
	},
};
export const ReviewDraft: Story = {
	beforeEach: () => unsentDraft(),
	play: async ({ canvas, canvasElement, userEvent }) => {
		const row = await canvas.findByRole("button", { name: /Harbor/ });
		const body = within(canvasElement.ownerDocument.body);
		await userEvent.pointer({ target: row, keys: "[MouseRight]" });
		await userEvent.click(
			await body.findByRole("menuitem", { name: /Remove from LovelyGit/ }),
		);
		const dialog = await body.findByRole("alertdialog");
		await expect(dialog).toHaveAccessibleDescription(/unsent commit/);
		await userEvent.click(body.getByRole("button", { name: /Discard draft/ }));
		await waitFor(() =>
			expect(body.queryByRole("alertdialog")).not.toBeInTheDocument(),
		);
		await expectOverlayCleanup(canvasElement);
		await expect(row).not.toBeInTheDocument();
		await expect(getCommitDraft(sampleRepository.id).normal.title).toBe("");
	},
};
