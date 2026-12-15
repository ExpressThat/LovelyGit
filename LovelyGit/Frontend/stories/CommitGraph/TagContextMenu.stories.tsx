import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, within } from "storybook/test";
import { TagContextMenu } from "@/components/CommitGraph/components/TagContextMenu";
import { harborCommit } from "../../.storybook/tagCheckoutFixture";
import { expectFullyVisible, expectOverlayCleanup } from "../checks";

const meta = {
	title: "Commit graph/TagContextMenu",
	component: TagContextMenu,
	args: {
		children: <button type="button">Tag harbor</button>,
		tagName: "harbor",
		commitHash: harborCommit,
		disabled: false,
		onAction: fn(),
		onCreateBranch: fn(),
		remoteName: null,
	},
	parameters: {
		docs: {
			description: {
				component:
					"Right-click a tag in the sidebar or a graph pill. Arrow keys navigate and Escape returns to the graph. Checkout passes the selected tag and commit to the review dialog. Remote actions require a remote, and checkout is disabled while a mutation is pending.",
			},
		},
	},
} satisfies Meta<typeof TagContextMenu>;
export default meta;
type Story = StoryObj<typeof meta>;
export const ReviewCommit: Story = {
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await userEvent.pointer({
			target: canvas.getByRole("button"),
			keys: "[MouseRight]",
		});
		const menu = await body.findByRole("menu");
		await expectFullyVisible(menu);
		await expect(
			within(menu).getByRole("menuitem", { name: /Push to remote/ }),
		).toHaveAttribute("aria-disabled", "true");
		await userEvent.click(
			within(menu).getByRole("menuitem", { name: /Checkout harbor detached/ }),
		);
		await expectOverlayCleanup(canvasElement);
		await expect(args.onAction).toHaveBeenCalledWith(
			{
				type: "checkout",
				commitHash: harborCommit,
				returnFocus: expect.any(Function),
			},
			"harbor",
		);
	},
};
export const BusyPill: Story = {
	args: { disabled: true, inline: true, remoteName: "origin" },
	globals: { theme: "Midnight" },
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		await userEvent.pointer({
			target: canvas.getByRole("button"),
			keys: "[MouseRight]",
		});
		const menu = await body.findByRole("menu");
		await expectFullyVisible(menu);
		await expect(
			within(menu).getByRole("menuitem", { name: /Checkout harbor detached/ }),
		).toHaveAttribute("aria-disabled", "true");
		await expect(args.onAction).not.toHaveBeenCalled();
	},
};
