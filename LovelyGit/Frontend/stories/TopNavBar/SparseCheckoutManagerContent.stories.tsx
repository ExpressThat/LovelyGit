import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, waitFor, within } from "storybook/test";
import { SparseCheckoutManagerContent } from "@/components/TopNavBar/components/SparseCheckoutManagerContent";
import { Dialog } from "@/components/ui/dialog";
import { showSparse } from "../../.storybook/sparseFixture";
import {
	expectFits,
	expectFocused,
	expectFullyVisible,
	expectZoomedDialogFits,
} from "../checks";

const id = "sparse-panel";
const meta = {
	title: "Sparse checkout/Panel",
	component: SparseCheckoutManagerContent,
	args: { repositoryId: id },
	render: (args) => (
		<Dialog open>
			<SparseCheckoutManagerContent {...args} />
		</Dialog>
	),
	parameters: {
		docs: {
			description: {
				component:
					"Reads the active selection for repositoryId. Retry reads again after an offline drive or an uncertain result. Tab from the editor to Cone mode and use Space to switch between directories and ordered Git patterns. A refusal keeps your draft. onBusyChange keeps the parent open while Git changes the working tree.",
			},
		},
	},
} satisfies Meta<typeof SparseCheckoutManagerContent>;
export default meta;
type Story = StoryObj<typeof meta>;

export const ProtectIgnoredFiles: Story = {
	beforeEach: () => showSparse(id, { reject: "Set" }),
	play: async ({ canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		const panel = await body.findByRole("dialog");
		await expectFullyVisible(panel);
		const editor = await body.findByRole("textbox", { name: "Directories" });
		const apply = body.getByRole("button", { name: "Enable sparse checkout" });
		await expect(apply).toBeDisabled();
		await userEvent.type(editor, "docs");
		await userEvent.click(apply);
		await expect(await body.findByRole("alert")).toHaveTextContent(
			"src/dev.local",
		);
		await expectFocused(editor);
		await expect(editor).toHaveValue("docs");
		await expectFits(panel);
		await expectZoomedDialogFits(panel);
		await userEvent.keyboard("{End}{Enter}src");
		await userEvent.click(apply);
		await expect(
			await body.findByText("Sparse working tree active"),
		).toBeVisible();
		await expect(editor).toHaveValue("docs\nsrc");
		await expect(body.queryByRole("alert")).toBeNull();
	},
};
export const Reconnect: Story = {
	globals: { theme: "Midnight" },
	beforeEach: () => showSparse(id, { offline: true, text: "src" }),
	play: async ({ canvasElement, userEvent }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("dialog"));
		await expect(await body.findByRole("alert")).toHaveTextContent("offline");
		await expect(body.queryByRole("textbox")).toBeNull();
		await userEvent.click(body.getByRole("button", { name: "Retry" }));
		const editor = await body.findByRole("textbox", { name: "Directories" });
		await expect(editor).toHaveValue("src");
		const apply = body.getByRole("button", { name: "Apply selection" });
		await waitFor(() => expect(apply).toBeEnabled());
		// Let the dialog restore focus after Retry unmounts before starting Tab navigation.
		await new Promise(requestAnimationFrame);
		await userEvent.click(editor);
		await expectFocused(editor);
		await userEvent.tab();
		const mode = body.getByRole("switch", { name: "Cone mode" });
		await expectFocused(mode);
		await expect(mode).toBeChecked();
		await userEvent.keyboard(" ");
		await expect(mode).not.toBeChecked();
		await expectFocused(mode);
		await userEvent.clear(editor);
		await userEvent.type(editor, "/*{Enter}!/vendor/");
		await userEvent.click(apply);
		await expect(
			await body.findByText("2 selections checked out"),
		).toBeVisible();
		await expect(
			body.getByRole("textbox", { name: "Git ignore-style patterns" }),
		).toHaveValue("/*\n!/vendor/");
	},
};
export const Reading: Story = {
	beforeEach: () => showSparse(id, { blockRead: true }),
	play: async ({ canvasElement }) => {
		const body = within(canvasElement.ownerDocument.body);
		await expectFullyVisible(await body.findByRole("dialog"));
		await expect(body.getByRole("status")).toHaveTextContent(
			"Reading sparse checkout",
		);
		await expect(body.queryByRole("textbox")).toBeNull();
		await expect(body.queryByText("Full working tree active")).toBeNull();
	},
};
