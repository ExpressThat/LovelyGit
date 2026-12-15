import type { Meta, StoryObj } from "@storybook/react-vite";
import { type ComponentProps, useState } from "react";
import { expect, fn, waitFor } from "storybook/test";
import { WorkingChangesPanel } from "@/components/WorkingChanges/WorkingChangesPanel";
import {
	forgetCommitDraft,
	getCommitDraft,
	withRepositoryClose,
} from "@/lib/commitDrafts";
import {
	sampleRepository,
	slowCommitRepositoryId,
} from "../../.storybook/fixtureBridge";
import { expectFocused, expectFullyVisible } from "../checks";

const id = sampleRepository.id;
function Session(args: ComponentProps<typeof WorkingChangesPanel>) {
	const [open, setOpen] = useState(true);
	return (
		<div className="max-w-xl">
			<button
				className="rounded border bg-background px-2 text-foreground text-sm"
				type="button"
				onClick={() => setOpen(!open)}
			>
				{open ? "Close panel" : "Open panel"}
			</button>
			{open && (
				<div className="h-[820px] max-h-[85vh]">
					<WorkingChangesPanel {...args} />
				</div>
			)}
		</div>
	);
}

const meta = {
	title: "Working changes/WorkingChangesPanel",
	component: WorkingChangesPanel,
	parameters: {
		docs: {
			description: {
				component:
					"Inspect staged and unstaged files, then expand the commit composer. A draft stays in memory while this saved repository tab exists. Closing the panel keeps the message. Removing the repository asks before discarding the draft. The editor locks during removal and unlocks if it fails. Quitting the app clears drafts. Re-enable Amend to review the latest HEAD. The example bridge performs no Git operations.",
			},
		},
	},
	beforeEach: () => {
		const clean = () => {
			forgetCommitDraft(id);
			forgetCommitDraft(slowCommitRepositoryId);
		};
		clean();
		return clean;
	},
	render: (args) => <Session {...args} />,
	args: {
		repositoryId: id,
		totalCount: 1,
		changes: {
			staged: [
				{
					path: "map.txt",
					group: "Staged",
					status: "Modified",
					oldPath: null,
					additions: 1,
					deletions: 0,
					isBinary: false,
				},
			],
			unstaged: [],
			untracked: [],
			unmerged: [],
			isComplete: true,
			totalCount: 1,
		},
		error: null,
		isLoading: false,
		onCommitSuccess: fn(),
		onRefresh: fn(),
		onOpenFileBlame: fn(),
		onOpenFileHistory: fn(),
		onSelectFile: fn(),
	},
} satisfies Meta<typeof WorkingChangesPanel>;
export default meta;
type Story = StoryObj<typeof meta>;

export const ResumeDraft: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const button = () =>
			canvas.getByRole("button", { name: /Commit staged changes/ });
		const title = () => canvas.getByRole("textbox", { name: "Commit title" });
		await userEvent.click(button());
		await expectFocused(title());
		await userEvent.type(title(), "Restore the pier");
		await userEvent.tab();
		await userEvent.keyboard("Keep the stone steps.");
		await userEvent.click(
			canvas.getByRole("button", { name: "Collapse commit composer" }),
		);
		await expectFocused(button());
		await expect(button()).toHaveTextContent("Draft");
		await userEvent.click(canvas.getByRole("button", { name: "Close panel" }));
		await expect(
			canvas.queryByRole("textbox", { name: "Commit title" }),
		).not.toBeInTheDocument();
		await userEvent.click(canvas.getByRole("button", { name: "Open panel" }));
		await expect(button()).toHaveTextContent("Draft");
		await userEvent.click(button());
		await expectFocused(title());
		await expect(title()).toHaveValue("Restore the pier");
		await expect(
			canvas.getByRole("textbox", { name: "Commit body" }),
		).toHaveValue("Keep the stone steps.");
		await userEvent.click(canvas.getByRole("button", { name: "Commit" }));
		await waitFor(() => expect(title()).toHaveValue(""));
		await expect(args.onCommitSuccess).toHaveBeenCalledOnce();
		await expectFullyVisible(await canvas.findByText(/Quinn Ellis/));
	},
};

export const StaleAmend: Story = {
	globals: { theme: "Midnight" },
	play: async ({ canvas, userEvent, args }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: /Commit staged changes/ }),
		);
		const title = canvas.getByRole("textbox", { name: "Commit title" });
		await userEvent.type(title, "New work");
		const amend = () =>
			canvas.getByRole("switch", { name: "Amend last commit" });
		await userEvent.click(amend());
		await waitFor(() => expect(title).toHaveValue("Update harbor map"));
		await userEvent.click(canvas.getByRole("button", { name: "Amend commit" }));
		await expect(await canvas.findByRole("alert")).toHaveTextContent(
			"HEAD changed",
		);
		await expect(args.onCommitSuccess).not.toHaveBeenCalled();
		await expect(title).toHaveValue("Update harbor map");
		await userEvent.click(amend());
		await expect(title).toHaveValue("New work");
		await expect(canvas.queryByRole("alert")).not.toBeInTheDocument();
		await waitFor(() =>
			expect(canvas.queryByText(/Amending replaces/)).not.toBeInTheDocument(),
		);
		await expectFullyVisible(await canvas.findByText(/Quinn Ellis/));
	},
};

export const DelayedResponse: Story = {
	args: { repositoryId: slowCommitRepositoryId },
	play: async ({ canvas, userEvent, args }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: /Commit staged changes/ }),
		);
		const title = canvas.getByRole("textbox", { name: "Commit title" });
		await userEvent.type(title, "Check the signature");
		await userEvent.click(canvas.getByRole("button", { name: "Commit" }));
		await expect(await canvas.findByRole("alert")).toHaveTextContent(
			"Check the commit history before retrying",
		);
		await expect(args.onCommitSuccess).not.toHaveBeenCalled();
		await expect(title).toHaveValue("Check the signature");
		await expectFullyVisible(await canvas.findByText(/Quinn Ellis/));
	},
};
export const LockWhileClosing: Story = {
	play: async ({ canvas, userEvent, args }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: /Commit staged changes/ }),
		);
		const title = canvas.getByRole("textbox", { name: "Commit title" });
		await userEvent.type(title, "Preserve this draft");
		const failure = new Error("Database busy");
		await expect(
			withRepositoryClose(id, getCommitDraft(id), async () => {
				await waitFor(() => expect(title).toBeDisabled());
				await expect(
					canvas.getByRole("button", { name: "Commit" }),
				).toBeDisabled();
				throw failure;
			}),
		).rejects.toBe(failure);
		await waitFor(() => expect(title).toBeEnabled());
		await expect(title).toHaveValue("Preserve this draft");
		await expect(args.onCommitSuccess).not.toHaveBeenCalled();
	},
};
