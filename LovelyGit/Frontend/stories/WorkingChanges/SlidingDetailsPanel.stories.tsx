import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor, within } from "storybook/test";
import { SlidingDetailsPanel } from "@/components/DetailsPanel/SlidingDetailsPanel";
import { LovelyToaster } from "@/components/Toasts/LovelyToaster";
import { WorkingChangesPanel } from "@/components/WorkingChanges/WorkingChangesPanel";
import { forgetCommitDraft } from "@/lib/commitDrafts";
import { resetToastsForTests, toast } from "@/lib/toast";
import { sampleRepository } from "../../.storybook/fixtureBridge";
import {
	expectFocused,
	expectFullyVisible,
	expectPointerTarget,
} from "../checks";
import { workingPanel } from "../fixtures/workingPanel";

const meta = {
	title: "Working changes/SlidingDetailsPanel",
	component: SlidingDetailsPanel,
	parameters: {
		layout: "fullscreen",
		docs: {
			description: {
				component:
					"Hosts the active details surface beside the graph or full width on compact screens. Working Changes keeps notifications below the title bar, outside the scrolling file list and commit composer. The compact file diff hides the panel and moves notices back to the viewport. The dismiss button accepts Enter and Escape. Focus returns to the previous control or to Close working changes if that control became unavailable.",
			},
		},
	},
	args: {
		isOpen: true,
		contentKey: "workingChanges",
		title: "Working Changes",
		onClose: fn(),
		children: null,
	},
	render: (args) => (
		<div className="relative flex h-screen justify-end overflow-hidden">
			<SlidingDetailsPanel {...args}>
				<WorkingChangesPanel {...workingPanel()} />
			</SlidingDetailsPanel>
			<LovelyToaster />
		</div>
	),
	beforeEach: () => {
		const reset = () => {
			resetToastsForTests();
			forgetCommitDraft(sampleRepository.id);
		};
		reset();
		return reset;
	},
} satisfies Meta<typeof SlidingDetailsPanel>;
export default meta;
type Story = StoryObj<typeof meta>;

export const CommitWithFeedback: Story = {
	play: async ({ canvas, userEvent }) => {
		const panel = canvas.getByRole("complementary");
		await expectFullyVisible(panel);
		toast.success("Created Harbor", { duration: 0 });
		await expectFullyVisible(await canvas.findByText("Created Harbor"));
		const expand = canvas.getByRole("button", {
			name: /Commit staged changes/,
		});
		expand.scrollIntoView({ block: "nearest" });
		await expectPointerTarget(expand);
		await userEvent.click(expand);
		const title = canvas.getByRole("textbox", { name: "Commit title" });
		await expectFocused(title);
		await userEvent.type(title, "Repair the dock");
		toast.success("Staged all files", {
			id: "working-tree-index",
			duration: 0,
		});
		await expectFullyVisible(await canvas.findByText("Staged all files"));
		await expectFocused(title);
		const commit = canvas.getByRole("button", { name: "Commit" });
		commit.scrollIntoView({ block: "nearest" });
		await expectPointerTarget(commit);
		await expectPointerTarget(
			canvas.getByRole("button", { name: "Undo last commit" }),
		);
		const dock = within(panel).getByRole("region", { name: "Notifications" });
		await expect(dock.getBoundingClientRect().bottom).toBeLessThanOrEqual(
			commit.getBoundingClientRect().top,
		);
		await userEvent.click(commit);
		await waitFor(() => expect(title).toHaveValue(""));
		await expect(dock).toHaveTextContent("Staged all files");
	},
};

export const DismissWithoutClosing: Story = {
	globals: { theme: "Midnight" },
	play: async ({ canvas, userEvent, args }) => {
		const panel = canvas.getByRole("complementary");
		await expectFullyVisible(panel);
		const trigger = canvas.getByRole("button", {
			name: "Close working changes",
		});
		trigger.focus();
		const id = toast.loading("Updating index");
		await expectFullyVisible(await canvas.findByText("Updating index"));
		await expectFocused(trigger);
		await userEvent.tab();
		const dismiss = canvas.getByRole("button", {
			name: "Dismiss notification",
		});
		await expectFocused(dismiss);
		toast.error("Index locked", { id, duration: 0 });
		await expect(await canvas.findByRole("alert")).toHaveTextContent(
			"Index locked",
		);
		await expect(dismiss).toHaveAccessibleDescription("Index locked");
		await userEvent.keyboard("{Escape}");
		await waitFor(() =>
			expect(canvas.queryByRole("alert")).not.toBeInTheDocument(),
		);
		await expect(args.onClose).not.toHaveBeenCalled();
		await expectFocused(trigger);
		await expect(panel).toBeVisible();
	},
};
export const WhileViewingFile: Story = {
	args: { isCoveredOnCompact: true },
	play: async ({ canvas, canvasElement }) => {
		const view = canvasElement.ownerDocument.defaultView;
		const compact = view?.matchMedia("(max-width: 1000px)").matches;
		const panel = canvasElement.querySelector("aside");
		toast.info("Reviewing staged changes", { duration: 0 });
		const message = await canvas.findByText("Reviewing staged changes");
		await expectFullyVisible(message);
		await expect(panel?.contains(message)).toBe(!compact);
		await expect(
			canvas.getAllByRole("button", { name: "Dismiss notification" }),
		).toHaveLength(1);
	},
};
