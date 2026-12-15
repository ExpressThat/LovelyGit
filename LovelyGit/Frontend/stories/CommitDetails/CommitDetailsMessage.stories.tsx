import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { CommitDetailsMessage } from "@/components/CommitDetails/CommitDetailsMessage";
import { commit } from "../fixtures/commit";

const meta = {
	title: "Commit details/CommitDetailsMessage",
	component: CommitDetailsMessage,
	parameters: {
		docs: {
			description: {
				component:
					"Renders the body below the separately displayed subject. Focus the region to scroll a long message with Home, End or the arrow keys.",
			},
		},
	},
	args: { message: commit.message },
} satisfies Meta<typeof CommitDetailsMessage>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Description: Story = {
	play: async ({ canvas }) => {
		const body = canvas.getByRole("region", { name: "Commit message" });
		await expect(body).toHaveTextContent(commit.body);
		await expect(body).not.toHaveTextContent(commit.subject);
	},
};
export const LongMessage: Story = {
	args: { message: commit.message + "\nAnother line".repeat(100) },
	play: async ({ canvas, userEvent }) => {
		const body = canvas.getByRole("region", { name: "Commit message" });
		await expect(getComputedStyle(body).overflowY).toBe("auto");
		body.focus();
		await userEvent.keyboard("{End}");
		await expect(body.scrollTop).toBeGreaterThan(0);
		await userEvent.keyboard("{Home}");
		await expect(body.scrollTop).toBe(0);
	},
};
