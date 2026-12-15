// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, expect, it, vi } from "vitest";
import { copyToClipboard } from "@/components/CommitGraph/utils/clipboard";
import {
	openRemoteWebResource,
	openRepositoryTerminal,
	revealKnownRepository,
} from "@/components/TopNavBar/components/RepositoryCommands";
import { CommandPalette } from "./CommandPalette";

const context = vi.hoisted(() => ({
	currentRepository: { id: "selected", path: "Z:/gone" },
	currentRepositoryId: "selected",
	repositories: [{ id: "other", path: "C:/other", name: "Harbor" }],
	setCurrentRepositoryId: vi.fn(),
}));
vi.mock("@/lib/repositoryContext", () => ({
	useRepositoryContext: () => context,
}));

vi.mock("@/components/CommitGraph/utils/clipboard", () => ({
	copyToClipboard: vi.fn(),
}));
vi.mock("@/components/TopNavBar/components/RepositoryCommands", () => ({
	openRemoteWebResource: vi.fn(),
	openRepositoryTerminal: vi.fn(),
	revealKnownRepository: vi.fn(),
}));

beforeEach(() => vi.clearAllMocks());

const actions = {
	onOpenChange: vi.fn(),
	onOpenCommitSearch: vi.fn(),
	onCreateBranch: vi.fn(),
	onManageRemotes: vi.fn(),
	onManageStashes: vi.fn(),
	onOpenSettings: vi.fn(),
	onOpenWorkingChanges: vi.fn(),
	onRefreshRepository: vi.fn(),
};

it("keeps unavailable repository commands inert while retaining navigation and path copying", async () => {
	const user = userEvent.setup();
	const view = render(
		<CommandPalette {...actions} open repositoryReady={false} />,
	);
	const working = await screen.findByRole("button", {
		name: /Open Working Changes/,
	});
	expect(working).toBeDisabled();
	expect(
		screen.getByRole("button", { name: /Copy Repository Path/ }),
	).toBeEnabled();
	await user.click(screen.getByRole("textbox", { name: "Search commands" }));
	await user.keyboard("{Enter}");
	expect(actions.onOpenWorkingChanges).not.toHaveBeenCalled();
	expect(actions.onOpenChange).not.toHaveBeenCalled();
	await user.click(screen.getByRole("button", { name: /Switch to Harbor/ }));
	expect(context.setCurrentRepositoryId).toHaveBeenCalledWith("other");
	expect(actions.onOpenChange).toHaveBeenCalledWith(false);

	view.rerender(<CommandPalette {...actions} open repositoryReady />);
	await user.click(
		screen.getByRole("button", { name: /Open Working Changes/ }),
	);
	expect(actions.onOpenWorkingChanges).toHaveBeenCalledOnce();
});

it.each([
	{
		name: /Open Repository on Remote/,
		run: openRemoteWebResource,
		params: ["selected", "Repository"],
	},
	{
		name: /Open Repository in Terminal/,
		run: openRepositoryTerminal,
		params: ["selected"],
	},
	{
		name: /Show Repository in File Explorer/,
		run: revealKnownRepository,
		params: ["selected"],
	},
])("rechecks availability before invoking $name on the selected tab", async ({
	name,
	run,
	params,
}) => {
	const user = userEvent.setup();
	const view = render(<CommandPalette {...actions} open repositoryReady />);
	const button = screen.getByRole("button", { name });
	await user.hover(button);
	view.rerender(<CommandPalette {...actions} open repositoryReady={false} />);
	expect(button).toBeDisabled();
	await user.click(button);
	await user.keyboard("{Enter}");
	expect(run).not.toHaveBeenCalled();
	expect(actions.onOpenChange).not.toHaveBeenCalled();
	view.rerender(<CommandPalette {...actions} open repositoryReady />);
	await user.click(screen.getByRole("button", { name }));
	expect(run).toHaveBeenCalledExactlyOnceWith(...params);
	expect(actions.onOpenChange).toHaveBeenCalledExactlyOnceWith(false);
	expect(context.setCurrentRepositoryId).not.toHaveBeenCalled();
});

it("copies the saved path without opening an offline checkout", async () => {
	const user = userEvent.setup();
	render(<CommandPalette {...actions} open repositoryReady={false} />);
	await user.click(
		screen.getByRole("button", { name: /Copy Repository Path/ }),
	);
	expect(copyToClipboard).toHaveBeenCalledExactlyOnceWith(
		"Z:/gone",
		"Repository path",
	);
	expect(revealKnownRepository).not.toHaveBeenCalled();
	expect(context.setCurrentRepositoryId).not.toHaveBeenCalled();
	expect(actions.onOpenChange).toHaveBeenCalledExactlyOnceWith(false);
});
