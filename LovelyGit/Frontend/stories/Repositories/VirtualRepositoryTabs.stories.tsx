import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor, within } from "storybook/test";
import { RepositoryTab } from "@/components/TopNavBar/components/RepositoryTab";
import { VirtualRepositoryTabs } from "@/components/TopNavBar/components/VirtualRepositoryTabs";
import { getCommitDraft } from "@/lib/commitDrafts";
import {
	expectFocused,
	expectFullyVisible,
	expectPointerTarget,
} from "../checks";
import { unsentDraft } from "../fixtures/unsentDraft";

const select = fn();
const close = fn(async () => {});
const meta = {
	title: "Repositories/VirtualRepositoryTabs",
	component: VirtualRepositoryTabs,
	args: {
		currentRepositoryId: "999",
		repositories: Array.from({ length: 1000 }, (_, index) => ({
			id: String(index),
			name: `Project ${index}`,
			path: `Z:/Work/${index}`,
		})),
		renderTab: (repository) => (
			<RepositoryTab
				repository={repository}
				currentRepositoryId="999"
				isLoadingRepositories={false}
				closeRepository={close}
				setCurrentRepositoryId={select}
				onError={fn()}
			/>
		),
	},
	decorators: [
		(Story) => (
			<div className="flex max-w-sm">
				<Story />
			</div>
		),
	],
	parameters: {
		docs: {
			description: {
				component:
					"Renders a horizontal window into a large repository list. The active ID determines the initial viewport. Tab from the repository name to its close button. Draft confirmation works even at the far end of the strip.",
			},
		},
	},
} satisfies Meta<typeof VirtualRepositoryTabs>;
export default meta;
type Story = StoryObj<typeof meta>;
export const DistantDraft: Story = {
	beforeEach: () => unsentDraft("999"),
	play: async ({ canvas, canvasElement, userEvent }) => {
		const tab = await canvas.findByRole("button", { name: "Project 999" });
		await waitFor(() => expectPointerTarget(tab));
		await expect(tab).toHaveAttribute("aria-current", "page");
		await expect(canvas.getAllByRole("button").length).toBeLessThan(40);
		tab.focus();
		await userEvent.tab();
		const button = canvas.getByRole("button", {
			name: "Close Project 999 tab",
		});
		await expectFocused(button);
		await userEvent.keyboard("{Enter}");
		const dialog = await within(canvasElement.ownerDocument.body).findByRole(
			"alertdialog",
		);
		await expectFullyVisible(dialog);
		await expect(dialog).toHaveAccessibleDescription(/unsent commit/);
		await userEvent.keyboard("{Escape}");
		await expectFocused(button);
		await expect(close).not.toHaveBeenCalled();
		await expect(select).not.toHaveBeenCalled();
		await expect(getCommitDraft("999").normal.title).toBe("Check tide marks");
	},
};
