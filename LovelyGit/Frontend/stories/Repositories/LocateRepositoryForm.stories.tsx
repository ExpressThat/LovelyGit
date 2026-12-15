import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor } from "storybook/test";
import { LocateRepositoryForm } from "@/components/LocateRepositoryForm";
import { sampleRepository } from "../../.storybook/fixtureBridge";
import { expectFits, expectFocused } from "../checks";
import { withRepositories } from "../fixtures/withRepositories";

const meta = {
	title: "Repositories/LocateRepositoryForm",
	component: LocateRepositoryForm,
	decorators: [withRepositories],
	parameters: {
		docs: {
			description: {
				component:
					"Updates a saved path after a repository moves. Enter a folder or browse, check the proposed path, then press Enter or Reconnect. Escape cancels. The picker here selects Z:/Moved/Harbor in memory. Other locations demonstrate retryable errors.",
			},
		},
	},
	args: {
		repositoryId: sampleRepository.id,
		previousPath: "Z:/Work/Harbor",
		checking: false,
		onCancel: fn(),
		onReconnected: fn(),
	},
	render: (args) => (
		<div style={{ width: 320, maxWidth: "100%" }}>
			<LocateRepositoryForm {...args} />
		</div>
	),
} satisfies Meta<typeof LocateRepositoryForm>;
export default meta;
type Story = StoryObj<typeof meta>;

export const BrowseThenConfirm: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const field = canvas.getByRole("textbox", {
			name: "New repository folder",
		});
		const saved = canvas.getByRole("status", { name: "Selected repository" });
		const submit = canvas.getByRole("button", { name: "Reconnect" });
		await expect(submit).toBeDisabled();
		await userEvent.click(canvas.getByRole("button", { name: "Browse" }));
		await expect(field).toHaveValue("Z:/Moved/Harbor");
		await expectFocused(field);
		await expect(saved).toHaveTextContent("Z:/Work/Harbor");
		await expect(args.onReconnected).not.toHaveBeenCalled();
		await userEvent.click(submit);
		await waitFor(() => expect(saved).toHaveTextContent("Z:/Moved/Harbor"));
		await expect(args.onReconnected).toHaveBeenCalledTimes(1);
	},
};

export const InvalidFolder: Story = {
	globals: { theme: "Midnight" },
	play: async ({ canvas, userEvent, args }) => {
		const field = canvas.getByRole("textbox", {
			name: "New repository folder",
		});
		await userEvent.type(field, "Z:/Removed/Harbor{Enter}");
		const alert = await canvas.findByRole("alert");
		await expect(alert).toHaveTextContent("missing or inaccessible");
		await expect(field).toHaveAccessibleDescription(/missing or inaccessible/);
		await expectFocused(field);
		await expect(
			canvas.getByRole("button", { name: "Reconnect" }),
		).toBeEnabled();
		await expect(
			canvas.getByRole("status", { name: "Selected repository" }),
		).toHaveTextContent("Z:/Work/Harbor");
		await expectFits(canvas.getByRole("form", { name: "Locate repository" }));
		await expect(args.onReconnected).not.toHaveBeenCalled();
	},
};

export const CheckingOriginal: Story = {
	args: { checking: true },
	play: async ({ canvas, userEvent, args }) => {
		const field = canvas.getByRole("textbox", {
			name: "New repository folder",
		});
		await userEvent.type(field, "Z:/Moved/Harbor{Enter}");
		await expect(
			canvas.getByRole("button", { name: "Reconnect" }),
		).toBeDisabled();
		await userEvent.keyboard("{Escape}");
		await expect(args.onCancel).toHaveBeenCalledTimes(1);
		await expect(args.onReconnected).not.toHaveBeenCalled();
	},
};
