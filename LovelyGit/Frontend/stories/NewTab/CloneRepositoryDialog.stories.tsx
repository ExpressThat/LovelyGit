import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, waitFor, within } from "storybook/test";
import { CloneRepositoryDialog } from "@/components/NewTab/CloneRepositoryDialog";
import { expectFocused, expectOverlayCleanup } from "../checks";
import { withRepositories } from "../fixtures/withRepositories";

const meta = {
	title: "New tab/CloneRepositoryDialog",
	component: CloneRepositoryDialog,
	decorators: [withRepositories],

	parameters: {
		docs: {
			description: {
				component:
					"Derives the local folder from the remote URL until you edit it. The workshop returns a simulated clone without network or disk access.",
			},
		},
	},
} satisfies Meta<typeof CloneRepositoryDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Complete: Story = {
	play: async ({ canvas, canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		await userEvent.click(
			canvas.getByRole("button", { name: "Clone Repository" }),
		);
		const dialog = within(
			await body.findByRole("dialog", { name: "Clone repository" }),
		);
		const submit = dialog.getByRole("button", { name: "Clone and open" });
		await expect(submit).toBeDisabled();
		await userEvent.type(
			dialog.getByRole("textbox", { name: "Repository URL" }),
			"https://example.test/team/Jetty.git",
		);
		const folder = dialog.getByRole("textbox", {
			name: "Repository folder name",
		});
		await expect(folder).toHaveValue("Jetty");
		await userEvent.type(
			dialog.getByRole("textbox", { name: "Destination folder" }),
			"Z:/Work",
		);
		const shallow = dialog.getByRole("checkbox", { name: "Shallow clone" });
		await userEvent.click(shallow);
		await expect(shallow).toBeChecked();
		await expect(
			dialog.getByRole("checkbox", { name: "Initialize submodules" }),
		).not.toBeChecked();
		await expect(submit).toBeEnabled();
		await userEvent.click(submit);
		await waitFor(() =>
			expect(body.queryByRole("dialog")).not.toBeInTheDocument(),
		);
		await expectOverlayCleanup(canvasElement);
		await expect(
			canvas.getByRole("status", { name: "Selected repository" }),
		).toHaveTextContent("Z:/Work/Jetty");
	},
};
export const CancelByKeyboard: Story = {
	play: async ({ canvas, canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		const trigger = canvas.getByRole("button", { name: "Clone Repository" });
		await userEvent.click(trigger);
		await body.findByRole("dialog", { name: "Clone repository" });
		await userEvent.keyboard("{Escape}");
		await expectFocused(trigger);
		await expect(
			canvas.getByRole("status", { name: "Selected repository" }),
		).toHaveTextContent("Z:/Work/Harbor");
	},
};
export const RequiredFields: Story = {
	play: async ({ canvas, canvasElement, userEvent }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: "Clone Repository" }),
		);
		const body = within(canvasElement.ownerDocument.body);
		const dialog = await body.findByRole("dialog", {
			name: "Clone repository",
		});
		await expect(
			within(dialog).getByRole("button", { name: "Clone and open" }),
		).toBeDisabled();
		await waitFor(() => expect(getComputedStyle(dialog).opacity).toBe("1"));
	},
};
