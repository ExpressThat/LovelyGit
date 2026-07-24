import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { CommitDetailsDate } from "@/components/CommitDetails/CommitDetailsDate";

const meta = {
	title: "Commit details/CommitDetailsDate",
	component: CommitDetailsDate,
	parameters: {
		docs: {
			description: {
				component:
					"Displays the local time and exposes its UTC equivalent in a time element. Unsupported dates get an explicit warning.",
			},
		},
	},
	args: { seconds: -1 },
} satisfies Meta<typeof CommitDetailsDate>;
export default meta;
type Story = StoryObj<typeof meta>;

export const BeforeEpoch: Story = {
	play: async ({ canvasElement }) => {
		await expect(canvasElement.querySelector("time")).toHaveAttribute(
			"datetime",
			"1969-12-31T23:59:59.000Z",
		);
	},
};
export const OutsideDateRange: Story = {
	args: { seconds: 8640000000001 },
	play: async ({ canvas }) => {
		await expect(
			canvas.getByRole("note", { name: "Invalid commit timestamp" }),
		).toHaveTextContent("Invalid timestamp");
	},
};
