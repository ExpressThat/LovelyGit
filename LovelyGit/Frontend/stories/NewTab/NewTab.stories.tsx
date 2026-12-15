import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";
import { NewTab } from "@/components/NewTab/NewTab";
import { expectFits } from "../checks";
import { withRepositories } from "../fixtures/withRepositories";

const meta = {
	title: "New tab/NewTab",
	component: NewTab,
	decorators: [withRepositories],

	parameters: {
		docs: {
			description: {
				component:
					"Start here to create, open, or clone a repository. At narrow widths the actions should wrap and stay reachable without horizontal scrolling.",
			},
		},
	},
} satisfies Meta<typeof NewTab>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Compact: Story = {
	render: () => (
		<div style={{ width: 320, maxWidth: "100%", height: 480 }}>
			<NewTab />
		</div>
	),
	play: async ({ canvas }) => {
		const heading = canvas.getByRole("heading", { name: "Open a repository" });
		const viewport = heading.closest(".overflow-auto");
		await expect(viewport).toBeInstanceOf(HTMLElement);
		await expect(
			canvas.getByRole("button", { name: "New Repository" }),
		).toBeVisible();
		await expect(
			canvas.getByRole("button", { name: "Open Repo" }),
		).toBeVisible();
		await expect(
			canvas.getByRole("button", { name: "Clone Repository" }),
		).toBeVisible();
		await expect(
			await canvas.findByRole("button", { name: /Harbor/ }),
		).toBeVisible();
		await expectFits(viewport as HTMLElement);
	},
};
