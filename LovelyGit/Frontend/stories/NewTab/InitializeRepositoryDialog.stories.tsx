import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, waitFor, within } from "storybook/test";
import { InitializeRepositoryDialog } from "@/components/NewTab/InitializeRepositoryDialog";
import { expectFocused, expectOverlayCleanup } from "../checks";
import { withRepositories } from "../fixtures/withRepositories";

const meta = {
	title: "New tab/InitializeRepositoryDialog",
	component: InitializeRepositoryDialog,
	decorators: [withRepositories],

	parameters: {
		docs: {
			description: {
				component:
					"Creates a repository on the selected initial branch. The example confirms the selected path using an in-memory response.",
			},
		},
	},
} satisfies Meta<typeof InitializeRepositoryDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Complete: Story = {
	play: async ({ canvas, canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		await userEvent.click(
			canvas.getByRole("button", { name: "New Repository" }),
		);
		const dialog = within(
			await body.findByRole("dialog", { name: "Create a repository" }),
		);
		const submit = dialog.getByRole("button", { name: "Create and open" });
		await expect(submit).toBeDisabled();
		await userEvent.type(
			dialog.getByRole("textbox", { name: "Repository name" }),
			"Jetty",
		);
		await expect(submit).toBeDisabled();
		await userEvent.type(
			dialog.getByRole("textbox", { name: "Location" }),
			"Z:/Work",
		);
		await expect(
			dialog.getByRole("textbox", { name: "Initial branch" }),
		).toHaveValue("main");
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
		const trigger = canvas.getByRole("button", { name: "New Repository" });
		await userEvent.click(trigger);
		await body.findByRole("dialog", { name: "Create a repository" });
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
			canvas.getByRole("button", { name: "New Repository" }),
		);
		const body = within(canvasElement.ownerDocument.body);
		const dialog = await body.findByRole("dialog", {
			name: "Create a repository",
		});
		await expect(
			within(dialog).getByRole("button", { name: "Create and open" }),
		).toBeDisabled();
		await waitFor(() => expect(getComputedStyle(dialog).opacity).toBe("1"));
	},
};
