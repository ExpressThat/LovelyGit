import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { BranchControl } from "@/components/TopNavBar/components/BranchControl";
import { BranchMenuContent } from "@/components/TopNavBar/components/BranchMenuContent";
import {
	invalidateRepositoryRefs,
	setCachedRepositoryRefs,
} from "@/lib/repositoryRefsCache";
import { sampleRepository } from "../../.storybook/fixtureBridge";
import { expectFocused, expectOverlayCleanup } from "../checks";
import { repositoryRefs } from "../fixtures/commit";

const meta = {
	title: "Top navigation/BranchControl",
	component: BranchControl,
	subcomponents: { BranchMenuContent },
	parameters: {
		docs: {
			description: {
				component:
					"Shows the current branch for the selected repository. If its name is unavailable, the control reports a detached HEAD only after a successful reference read confirms it. Open the switcher with Enter, type to filter branches and press Escape to return. The branch filter navigates with arrow keys and accepts only a loaded selection. Enter during text composition leaves the repository unchanged. Without a repository the switcher is disabled.",
			},
		},
	},
	beforeEach() {
		invalidateRepositoryRefs(sampleRepository.id);
		return () => invalidateRepositoryRefs(sampleRepository.id);
	},
	args: {
		repositoryId: sampleRepository.id,
		currentBranchName: "main",
		onBranchChanged: fn(),
		onOpenWorkingChanges: fn(),
		onRepositoryChanged: fn(),
	},
} satisfies Meta<typeof BranchControl>;
export default meta;
type Story = StoryObj<typeof meta>;

export const CurrentBranch: Story = {
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		const trigger = canvas.getByRole("button", { name: "Switch branch" });
		await expect(trigger).toHaveTextContent("main");
		trigger.focus();
		await userEvent.keyboard("{Enter}");
		const page = within(canvasElement.ownerDocument.body);
		const filter = await page.findByRole("textbox", {
			name: "Filter branches",
		});
		await userEvent.click(filter);
		await userEvent.keyboard("{ArrowDown}");
		await expect(filter).toHaveAttribute(
			"aria-activedescendant",
			"branch-switcher-item-0",
		);
		await userEvent.type(filter, "nonexistent");
		await expect(
			await page.findByText("No branches match this filter."),
		).toBeVisible();
		await expect(filter).not.toHaveAttribute("aria-controls");
		await userEvent.keyboard("{Enter}{Escape}");
		await expectOverlayCleanup(canvasElement);
		await expectFocused(trigger);
		await expect(args.onBranchChanged).not.toHaveBeenCalled();
	},
};

export const ReadFailed: Story = {
	args: { currentBranchName: null },
	play: async ({ canvas }) => {
		const trigger = canvas.getByRole("button", { name: "Switch branch" });
		await expect(trigger).toHaveTextContent("Branch unknown");
		await expect(trigger).toHaveAttribute("title", "Branch unknown");
	},
};

export const Detached: Story = {
	globals: { theme: "Midnight" },
	beforeEach() {
		setCachedRepositoryRefs(sampleRepository.id, {
			...repositoryRefs,
			currentBranchName: null,
		});
	},
	args: { currentBranchName: null },
	play: async ({ canvas }) => {
		await expect(
			canvas.getByRole("button", { name: "Switch branch" }),
		).toHaveTextContent("Detached HEAD");
	},
};

export const NoRepository: Story = {
	args: { repositoryId: null, currentBranchName: null },
	play: async ({ canvas }) => {
		const trigger = canvas.getByRole("button", { name: "Switch branch" });
		await expect(trigger).toBeDisabled();
		await expect(trigger).toHaveTextContent("No repository");
	},
};
