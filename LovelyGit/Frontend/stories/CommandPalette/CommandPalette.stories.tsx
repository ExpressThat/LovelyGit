import type { Meta, StoryObj } from "@storybook/react-vite";
import { useState } from "react";
import { expect, fn, waitFor, within } from "storybook/test";
import { CommandPalette } from "@/components/CommandPalette/CommandPalette";
import { Button } from "@/components/ui/button";
import {
	RepositoryProvider,
	useRepositoryContext,
} from "@/lib/repositoryContext";
import { deferred } from "@/test/remoteSync";
import {
	sampleRepository,
	setSavedRepositoryFixture,
} from "../../.storybook/fixtureBridge";
import {
	expectFocused,
	expectFullyVisible,
	expectOverlayCleanup,
	expectZoomedDialogFits,
} from "../checks";

const team = {
	id: "team",
	name: "Harbor",
	path: "C:/Team/Harbor",
};

const meta = {
	title: "Navigation/CommandPalette",
	component: CommandPalette,
	args: {
		open: false,
		onOpenChange: fn(),
		onOpenCommitSearch: fn(),
		onCreateBranch: fn(),
		onManageRemotes: fn(),
		onManageStashes: fn(),
		onOpenSettings: fn(),
		onOpenWorkingChanges: fn(),
		onRefreshRepository: fn(),
	},
	decorators: [
		(Story) => (
			<RepositoryProvider>
				<Story />
			</RepositoryProvider>
		),
	],
	render: function Demo(args) {
		const [open, setOpen] = useState(args.open);
		const { currentRepository } = useRepositoryContext();
		return (
			<>
				<Button onClick={() => setOpen(true)}>Open command palette</Button>
				<p>{currentRepository?.path ?? "New Tab"}</p>
				<CommandPalette
					{...args}
					open={open}
					onOpenChange={(next) => {
						setOpen(next);
						args.onOpenChange(next);
					}}
				/>
			</>
		);
	},
	parameters: {
		docs: {
			description: {
				component:
					"Ctrl+K opens the command palette. Type @ or press Repositories to search only saved tabs. Exact names come first, then prefixes and other matches. Both slash styles work in paths. Arrow keys move the selection, Enter runs it and Escape cancels. The status announces the selected name, path and position. Long lists render a window of rows. Unavailable repositories keep navigation enabled.",
			},
		},
	},
} satisfies Meta<typeof CommandPalette>;
export default meta;
type Story = StoryObj<typeof meta>;

async function searchBox(canvasElement: HTMLElement) {
	const body = within(canvasElement.ownerDocument.body);
	const dialog = await body.findByRole("dialog", { name: "Command palette" });
	await expectFullyVisible(dialog);
	const input = body.getByRole("textbox", { name: "Search commands" });
	await expectFocused(input);
	return { body, input, dialog };
}

export const SwitchByPath: Story = {
	beforeEach: () =>
		setSavedRepositoryFixture(async () => [sampleRepository, team]),
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		await canvas.findByText("Z:/Work/Harbor");
		const trigger = canvas.getByRole("button", {
			name: "Open command palette",
		});
		await userEvent.click(trigger);
		const { body, input } = await searchBox(canvasElement);
		await userEvent.type(input, "Harbor");
		const toggle = body.getByRole("button", { name: "Repositories only" });
		await userEvent.click(toggle);
		await expectFocused(input);
		await expect(toggle).toHaveAttribute("aria-pressed", "true");
		await expect(input).toHaveValue("@Harbor");
		await userEvent.keyboard(" team");
		await expect(body.getByRole("status")).toHaveTextContent(team.path);
		await userEvent.keyboard("{Enter}");
		await expectOverlayCleanup(canvasElement);
		await expect(await canvas.findByText(team.path)).toBeVisible();
		await expectFocused(trigger);
		await expect(args.onOpenSettings).not.toHaveBeenCalled();
	},
};

export const EmptyAndCancel: Story = {
	globals: { theme: "Midnight" },
	args: { repositoryReady: false },
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		const trigger = canvas.getByRole("button", {
			name: "Open command palette",
		});
		await userEvent.click(trigger);
		const { body, input } = await searchBox(canvasElement);
		await expect(
			body.getByRole("button", { name: /Open Working Changes/ }),
		).toBeDisabled();
		await userEvent.type(input, "@unknown{Enter}");
		await expect(body.getByText("No matching repositories")).toBeVisible();
		await expect(args.onOpenChange).not.toHaveBeenCalled();
		await userEvent.keyboard("{Escape}");
		await expectOverlayCleanup(canvasElement);
		await expectFocused(trigger);
	},
};

export const LongList: Story = {
	globals: { theme: "Midnight" },
	beforeEach: () =>
		setSavedRepositoryFixture(async () =>
			Array.from({ length: 1000 }, (_, i) => ({
				id: i === 0 ? sampleRepository.id : `repo-${i}`,
				name: `Harbor ${i}`,
				path: `C:/Work/Harbor-${i}`,
			})),
		),
	play: async ({ canvas, canvasElement, userEvent }) => {
		await canvas.findByText("C:/Work/Harbor-0");
		await userEvent.click(
			canvas.getByRole("button", { name: "Open command palette" }),
		);
		const { body, input, dialog } = await searchBox(canvasElement);
		await userEvent.type(input, "@");
		const list = dialog.querySelector("[data-command-palette-list=virtual]");
		if (!list) throw new Error("Expected a virtual result list");
		list.scrollTop = list.scrollHeight;
		await body.findByRole("button", { name: /Switch to Harbor 999/ });
		await userEvent.keyboard("harbor");
		await body.findByRole("button", { name: /Switch to Harbor 0 / });
		await waitFor(() => expect(list.scrollTop).toBe(0));
		await userEvent.keyboard("{ArrowUp}");
		await expect(body.getByRole("status")).toHaveTextContent("1000 of 1000");
		const last = await body.findByRole("button", {
			name: /Switch to Harbor 999/,
		});
		await waitFor(() =>
			expect(last.getBoundingClientRect().bottom).toBeLessThanOrEqual(
				dialog.getBoundingClientRect().bottom,
			),
		);
		await expect(
			body.getAllByRole("button", { name: /Switch to Harbor/ }).length,
		).toBeLessThan(30);
		await expectZoomedDialogFits(dialog);
		await expectFocused(input);
	},
};

export const Retry: Story = {
	beforeEach: () => {
		let failed = false;
		return setSavedRepositoryFixture(async () => {
			if (!failed) {
				failed = true;
				throw new Error("Could not read saved tabs.");
			}
			return [team];
		});
	},
	play: async ({ canvas, canvasElement, userEvent }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: "Open command palette" }),
		);
		const { body, input } = await searchBox(canvasElement);
		await userEvent.type(input, "@");
		await expect(await body.findByRole("alert")).toHaveTextContent(
			"Could not read saved tabs.",
		);
		await userEvent.click(body.getByRole("button", { name: "Try again" }));
		await expectFocused(input);
		await expect(
			await body.findByRole("button", { name: /Switch to Harbor/ }),
		).toBeEnabled();
		await expect(body.queryByRole("alert")).toBeNull();
	},
};

export const Commands: Story = {
	play: async ({ canvas, canvasElement, userEvent }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: "Open command palette" }),
		);
		const { body, input, dialog } = await searchBox(canvasElement);
		await expect(
			body.getByRole("button", { name: /Open Working Changes/ }),
		).toBeEnabled();
		await expectZoomedDialogFits(dialog);
		await userEvent.keyboard("{ArrowUp}");
		await expect(body.getByRole("status")).toHaveTextContent(
			/Switch to Harbor/,
		);
		await expectFocused(input);
	},
};

let loading = deferred<never[]>();

export const LoadingToEmpty: Story = {
	beforeEach: () => {
		loading = deferred<never[]>();
		return setSavedRepositoryFixture(() => loading.promise);
	},
	play: async ({ canvas, canvasElement, userEvent, args }) => {
		await userEvent.click(
			canvas.getByRole("button", { name: "Open command palette" }),
		);
		const { body, input } = await searchBox(canvasElement);
		await userEvent.type(input, "@{Enter}");
		await expect(body.getByText("Loading repositories…")).toBeVisible();
		loading.resolve([]);
		await expect(await body.findByText("No saved repositories")).toBeVisible();
		await expect(args.onOpenChange).not.toHaveBeenCalled();
	},
};
