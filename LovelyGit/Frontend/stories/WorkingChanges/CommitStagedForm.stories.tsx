import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn } from "storybook/test";
import { CommitStagedForm } from "@/components/WorkingChanges/CommitStagedForm";
import { sampleRepository } from "../../.storybook/fixtureBridge";
import { expectFits, expectFocused, expectFullyVisible } from "../checks";

const meta = {
	title: "Working changes/CommitStagedForm",
	component: CommitStagedForm,
	parameters: {
		docs: {
			description: {
				component:
					"The parent owns the message, staged count and amend preview. A collapsed composer shows Draft without revealing text. Expand to focus the title. Shift+Tab returns to the collapse control. A normal commit requires staged changes and a nonblank title. The Commit identity status announces the author. The separate Amend preview status announces the reviewed branch or detached HEAD and short commit ID. It can replace a message without staging files. Sign and Undo are separate actions.",
			},
		},
	},
	decorators: [
		(Story) => (
			<div className="w-full max-w-lg">
				<Story />
			</div>
		),
	],
	args: {
		repositoryId: sampleRepository.id,
		canCommit: true,
		stagedCount: 3,
		commitTitle: "Mark the west pier",
		commitBody: "Add the missing label.",
		isBusy: false,
		amendPreview: null,
		isCommitting: false,
		isLoadingAmendMessage: false,
		isSigningCommit: false,
		onExpandedChange: fn(),
		onCommit: fn(),
		onCommitTitleChange: fn(),
		onCommitBodyChange: fn(),
		onAmendChange: fn(),
		onSigningChange: fn(),
		onUndo: fn(),
	},
} satisfies Meta<typeof CommitStagedForm>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Draft: Story = {
	args: { isExpanded: false },
	play: async ({ canvas, userEvent, args }) => {
		const toggle = canvas.getByRole("button", {
			name: /Commit staged changes.*Draft.*3 staged/,
		});
		await expectFits(toggle);
		await expect(canvas.queryByText(args.commitTitle)).not.toBeInTheDocument();
		await userEvent.tab();
		await expectFocused(toggle);
		await userEvent.keyboard("{Enter}");
		await expect(args.onExpandedChange).toHaveBeenCalledWith(true);
		await expect(args.onCommit).not.toHaveBeenCalled();
	},
};

export const Ready: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const title = canvas.getByRole("textbox", { name: "Commit title" });
		await expect(title).toHaveValue(args.commitTitle);
		await expect(title).toHaveAccessibleDescription(
			/recommended title characters remaining/,
		);
		await expectFullyVisible(await canvas.findByText(/Quinn Ellis/));
		const sign = canvas.getByRole("switch", { name: "Sign this commit" });
		await userEvent.click(sign);
		await expect(args.onSigningChange).toHaveBeenCalledWith(
			true,
			expect.anything(),
		);
		await expect(args.onCommit).not.toHaveBeenCalled();
	},
};

export const BlankTitle: Story = {
	args: { commitTitle: "   " },
	play: async ({ canvas }) => {
		await expectFullyVisible(await canvas.findByText(/Quinn Ellis/));
		await expect(canvas.getByRole("button", { name: "Commit" })).toBeDisabled();
	},
};

export const Signing: Story = {
	args: { isSigningCommit: true, isCommitting: true, isBusy: true },
	globals: { theme: "Midnight" },
	play: async ({ canvas }) => {
		await expectFullyVisible(await canvas.findByText(/Quinn Ellis/));
		await expect(
			canvas.getByRole("button", { name: "Committing" }),
		).toBeDisabled();
		await expect(
			canvas.getByRole("button", { name: "Undo last commit" }),
		).toBeDisabled();
		await expect(
			canvas.getByRole("textbox", { name: "Commit title" }),
		).toBeDisabled();
		await expect(
			canvas.getByRole("switch", { name: "Sign this commit" }),
		).toBeChecked();
	},
};

export const Amend: Story = {
	args: {
		stagedCount: 0,
		amendPreview: { headReference: "refs/heads/harbor", hash: "a".repeat(40) },
	},
	play: async ({ canvas }) => {
		await expectFullyVisible(await canvas.findByText(/Quinn Ellis/));
		await expect(
			canvas.getByRole("status", { name: "Commit identity" }),
		).toHaveTextContent("Quinn Ellis <quinn@example.invalid>");
		await expect(
			canvas.getByRole("switch", { name: "Amend last commit" }),
		).toBeChecked();
		await expect(
			canvas.getByRole("status", { name: "Amend preview" }),
		).toHaveTextContent("changes its hash");
		await expect(
			canvas.getByRole("status", { name: "Amend preview" }),
		).toHaveTextContent("harbor · aaaaaaaa");
		await expect(
			canvas.getByRole("button", { name: "Amend commit" }),
		).toBeEnabled();
	},
};

export const DetachedAmend: Story = {
	globals: { theme: "Midnight" },
	args: {
		stagedCount: 0,
		amendPreview: { headReference: "HEAD", hash: "b".repeat(40) },
	},
	play: async ({ canvas }) => {
		await expectFullyVisible(await canvas.findByText(/Quinn Ellis/));
		await expect(
			canvas.getByRole("status", { name: "Commit identity" }),
		).toHaveTextContent("Quinn Ellis <quinn@example.invalid>");
		await expect(
			canvas.getByRole("status", { name: "Amend preview" }),
		).toHaveTextContent("Detached HEAD · bbbbbbbb");
		await expectFits(canvas.getByRole("status", { name: "Amend preview" }));
	},
};
