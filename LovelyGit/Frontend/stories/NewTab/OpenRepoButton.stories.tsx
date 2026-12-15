import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, waitFor } from "storybook/test";
import { OpenRepoButton } from "@/components/NewTab/OpenRepoButton";
import { withRepositories } from "../fixtures/withRepositories";

const meta = {
	title: "New tab/OpenRepoButton",
	component: OpenRepoButton,
	decorators: [withRepositories],

	parameters: {
		docs: {
			description: {
				component:
					"Requests a folder through the desktop picker. The workshop simulates dismissal without reading a drive or changing the current selection.",
			},
		},
	},
} satisfies Meta<typeof OpenRepoButton>;
export default meta;
type Story = StoryObj<typeof meta>;

export const DismissPicker: Story = {
	play: async ({ canvas, userEvent }) => {
		const selection = canvas.getByRole("status", {
			name: "Selected repository",
		});
		await waitFor(() => expect(selection).toHaveTextContent("Z:/Work/Harbor"));
		const button = canvas.getByRole("button", { name: "Open Repo" });
		await userEvent.click(button);
		await expect(button).toBeEnabled();
		await expect(selection).toHaveTextContent("Z:/Work/Harbor");
	},
};
