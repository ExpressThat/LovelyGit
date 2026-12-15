import type { Meta, StoryObj } from "@storybook/react-vite";
import type { ComponentProps } from "react";
import { expect, fn, waitFor, within } from "storybook/test";
import { TagContextMenu } from "@/components/CommitGraph/components/TagContextMenu";
import { TagManagementDialogs } from "@/components/CommitGraph/components/TagManagementDialogs";
import { useTagMutations } from "@/components/CommitGraph/hooks/useTagMutations";
import { resetToastsForTests } from "@/lib/toast";
import { harborCommit, tagTrial } from "../../.storybook/tagCheckoutFixture";
import {
	expectFocused,
	expectFullyVisible,
	expectOverlayCleanup,
} from "../checks";

function Tags(props: ComponentProps<typeof TagManagementDialogs>) {
	const controller = useTagMutations(props);
	return (
		<>
			<TagContextMenu
				commitHash={harborCommit}
				disabled={controller.busyTag !== null}
				onAction={controller.manageTag}
				onCreateBranch={fn()}
				remoteName={props.remoteName}
				tagName="harbor"
			>
				<button type="button">Tag harbor</button>
			</TagContextMenu>
			<TagManagementDialogs {...props} controller={controller} />
		</>
	);
}

const meta = {
	title: "Commit graph/TagManagementDialogs",
	component: TagManagementDialogs,
	args: {
		repositoryId: "tags",
		tagCommit: null,
		existingTagNames: ["harbor"],
		remoteName: null,
		onCreateOpenChange: fn(),
		onRepositoryChanged: fn(),
		controller: {
			busyTag: null,
			checkoutTag: null,
			deleteTagName: null,
			deleteRemoteTagName: null,
			deleteRemoteTag: fn(),
			deleteTag: fn(),
			manageTag: fn(),
			setCheckoutTag: fn(),
			setDeleteRemoteTagName: fn(),
			setDeleteTagName: fn(),
		},
	},
	render: (args) => <Tags {...args} />,
	parameters: {
		docs: {
			description: {
				component:
					"Connects tag actions in the active repository to their lazy dialogs. The live controller remembers the selected commit even if refs refresh. Right-click the tag, choose checkout, and use Escape to cancel. Tab from Cancel to the confirmation and press Enter to switch. Changing repositories dismisses a pending review.",
			},
		},
	},
} satisfies Meta<typeof TagManagementDialogs>;
export default meta;
type Story = StoryObj<typeof meta>;

export const CancelAndReopen: Story = {
	beforeEach: () => {
		const release = tagTrial("tags", "ready");
		return () => {
			release();
			resetToastsForTests();
		};
	},
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		const body = within(canvasElement.ownerDocument.body);
		const button = canvas.getByRole("button", { name: "Tag harbor" });
		async function open() {
			await userEvent.pointer({ target: button, keys: "[MouseRight]" });
			await expectFullyVisible(await body.findByRole("menu"));
			await userEvent.click(
				body.getByRole("menuitem", { name: /Checkout harbor detached/ }),
			);
			const dialog = await body.findByRole("dialog", {
				name: "Check out tag?",
			});
			await expectFullyVisible(await within(dialog).findByText(harborCommit));
			await expectFocused(
				within(dialog).getByRole("button", { name: "Cancel" }),
			);
		}
		await open();
		await userEvent.keyboard("{Escape}");
		await expectOverlayCleanup(canvasElement);
		await expectFocused(button);
		await expect(args.onRepositoryChanged).not.toHaveBeenCalled();
		await open();
		await userEvent.tab();
		await expectFocused(
			body.getByRole("button", { name: "Checkout detached" }),
		);
		await userEvent.keyboard("{Enter}");
		await waitFor(() =>
			expect(args.onRepositoryChanged).toHaveBeenCalledOnce(),
		);
		await expectOverlayCleanup(canvasElement);
		await expectFocused(button);
	},
};
