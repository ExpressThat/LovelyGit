import type { Meta, StoryObj } from "@storybook/react-vite";
import { useRef } from "react";
import { expect } from "storybook/test";
import { CommitDetailsHeader } from "@/components/CommitDetails/CommitDetailsHeader";
import { commit } from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitDetailsHeader",
	component: CommitDetailsHeader,
	parameters: {
		docs: {
			description: {
				component:
					"Displays author, date, signature presence and copy actions. Very long metadata collapses until the user expands it.",
			},
		},
	},
	args: { details: commit, headingRef: { current: null } },
	render: function Example(args) {
		const headingRef = useRef<HTMLHeadingElement>(null);
		return <CommitDetailsHeader {...args} headingRef={headingRef} />;
	},
} satisfies Meta<typeof CommitDetailsHeader>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Standard: Story = {
	play: async ({ canvas }) => {
		await expect(
			canvas.getByRole("heading", { name: commit.subject }),
		).toBeVisible();
		await expect(canvas.getByRole("group", { name: /Jo Ellis/ })).toBeVisible();
	},
};
export const LongSubject: Story = {
	args: {
		details: {
			...commit,
			subject: "Follow the rename across directories ".repeat(10),
		},
	},
	play: async ({ canvas, userEvent }) => {
		const button = canvas.getByRole("button", { name: "Show full metadata" });
		await userEvent.click(button);
		await expect(button).toHaveAttribute("aria-expanded", "true");
		await userEvent.click(button);
		await expect(button).toHaveAttribute("aria-expanded", "false");
	},
};
