import type { Meta, StoryObj } from "@storybook/react-vite";
import { useRef } from "react";
import { expect, fn } from "storybook/test";
import { CommitDetailsError } from "@/components/CommitDetails/CommitDetailsError";

const meta = {
	title: "Commit details/CommitDetailsError",
	component: CommitDetailsError,
	parameters: {
		docs: {
			description: {
				component:
					"Announces a failed load and offers a keyboard-accessible retry. The parent decides which request to repeat and where focus moves on success.",
			},
		},
	},
	args: {
		title: "Couldn’t load commit details",
		message: "The selected object is unavailable.",
		onRetry: fn(),
		retryButtonRef: { current: null },
	},
	render: function Example(args) {
		const retryButtonRef = useRef<HTMLButtonElement>(null);
		return <CommitDetailsError {...args} retryButtonRef={retryButtonRef} />;
	},
} satisfies Meta<typeof CommitDetailsError>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Retry: Story = {
	play: async ({ canvas, userEvent, args }) => {
		await expect(canvas.getByRole("alert")).toHaveTextContent(args.message);
		const button = canvas.getByRole("button", { name: "Retry" });
		button.focus();
		await userEvent.keyboard("{Enter}");
		await expect(args.onRetry).toHaveBeenCalledTimes(1);
	},
};

export const Midnight: Story = {
	...Retry,
	globals: { theme: "Midnight" },
};
