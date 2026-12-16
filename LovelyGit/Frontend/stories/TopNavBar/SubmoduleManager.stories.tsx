import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, waitFor, within } from "storybook/test";
import { SubmoduleManager } from "@/components/TopNavBar/components/SubmoduleManager";
import { resetToastsForTests } from "@/lib/toast";
import {
	moduleRow,
	moduleRows,
	showSubmodules,
} from "../../.storybook/submoduleFixture";
import {
	expectFocused,
	expectFullyVisible,
	expectOverlayCleanup,
	expectZoomedDialogFits,
} from "../checks";

const meta = {
	title: "Submodules/Manager",
	component: SubmoduleManager,
	args: { repositoryId: "submodules" },
	parameters: {
		docs: {
			description: {
				component:
					"Launches the lazy manager for the selected parent repository. The toolbar button is unavailable without a repository. Press Enter to open it and Escape to return. The filter matches names, paths and commit IDs. Deinitialize requires a separate checkout review. The isolated fixture never changes a real repository.",
			},
		},
	},
} satisfies Meta<typeof SubmoduleManager>;
export default meta;
type Story = StoryObj<typeof meta>;

export const ReviewAndRetry: Story = {
	beforeEach: () => {
		const dispose = showSubmodules("submodules", {
			rows: [moduleRow],
			rejectFirst: true,
		});
		return () => {
			dispose();
			resetToastsForTests();
		};
	},
	play: async ({ canvas, canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		const trigger = canvas.getByRole("button", { name: "Manage submodules" });
		trigger.focus();
		await userEvent.keyboard("{Enter}");
		const panel = await body.findByRole("dialog", { name: "Submodules" });
		await expectFullyVisible(panel);
		const remove = await body.findByRole("button", {
			name: "Deinitialize map-kit",
		});
		await expect(remove).toHaveAccessibleDescription(moduleRow.path);
		await userEvent.click(remove);
		const first = await body.findByRole("alertdialog", {
			name: "Deinitialize map-kit?",
		});
		await expectFullyVisible(first);
		await expectFocused(within(first).getByRole("button", { name: "Cancel" }));
		await userEvent.keyboard("{Escape}");
		await expectFocused(remove);
		await userEvent.keyboard("{Enter}");
		const prompt = within(await body.findByRole("alertdialog"));
		await expectFullyVisible(prompt.getByText(moduleRow.path));
		await expect(prompt.getByText(/ca1ef82/)).toBeVisible();
		const confirm = prompt.getByRole("button", { name: "Deinitialize" });
		await userEvent.click(confirm);
		await expect(await prompt.findByRole("alert")).toHaveTextContent(
			"Move ignored files",
		);
		await expectFocused(prompt.getByRole("button", { name: "Cancel" }));
		await expectZoomedDialogFits(body.getByRole("alertdialog"));
		await userEvent.tab();
		await expectFocused(confirm);
		await userEvent.keyboard("{Enter}");
		await expect(
			await body.findByRole("button", { name: "Initialize" }),
		).toBeEnabled();
		await expect(body.queryByRole("alertdialog")).toBeNull();
		await userEvent.keyboard("{Escape}");
		await expectOverlayCleanup(canvasElement);
		await expectFocused(trigger);
	},
};

export const FilterAndClear: Story = {
	globals: { theme: "Midnight" },
	beforeEach: () => showSubmodules("submodules", { rows: moduleRows }),
	play: async ({ canvas, canvasElement, userEvent }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: "Manage submodules" }),
		);
		const body = within(canvasElement.ownerDocument.body);
		const input = await body.findByRole("searchbox", {
			name: "Filter submodules",
		});
		await expectFullyVisible(await body.findByRole("dialog"));
		await body.findByText("3 configured");
		await userEvent.type(input, "b0711");
		await expect(body.getByRole("status")).toHaveTextContent("1 of 3");
		await expect(
			body.getByRole("button", { name: "Deinitialize ui-kit" }),
		).toBeDisabled();
		await userEvent.type(input, "xxxxx");
		await expectFullyVisible(body.getByText("No matching submodules."));
		await userEvent.click(body.getByRole("button", { name: "Clear filter" }));
		await expectFocused(input);
		await waitFor(() => expect(body.getAllByRole("article")).toHaveLength(3));
		await expectZoomedDialogFits(body.getByRole("dialog"));
	},
};

export const NoParent: Story = {
	args: { repositoryId: null },
	play: async ({ canvas }) => {
		await expect(
			canvas.getByRole("button", { name: "Manage submodules" }),
		).toBeDisabled();
	},
};
