// @vitest-environment jsdom

import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, expect, it, vi } from "vitest";
import { toast } from "@/lib/toast";
import { CommandPalette } from "./CommandPalette";

const context = vi.hoisted(() => ({
	currentRepository: null,
	currentRepositoryId: null,
	isLoadingRepositories: false,
	repositories: [] as { id: string; name: string; path: string }[],
	repositoryListError: null as string | null,
	reloadRepositories: vi.fn(),
	setCurrentRepositoryId: vi.fn(),
}));
vi.mock("@/lib/repositoryContext", () => ({
	useRepositoryContext: () => context,
}));
vi.mock("@/lib/toast", () => ({ toast: { error: vi.fn() } }));

function setup() {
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
	const dialog = (open = true) => (
		<CommandPalette {...actions} open={open} repositoryReady={false} />
	);
	const view = render(dialog());
	const input = screen.getByRole("textbox", { name: "Search commands" });
	const search = (value: string) =>
		fireEvent.input(input, { target: { value } });
	const key = (key: string) => fireEvent.keyDown(input, { key });
	return {
		input,
		actions,
		key,
		search,
		renderAgain: (open = true) => view.rerender(dialog(open)),
	};
}

beforeEach(() => {
	vi.resetAllMocks();
	context.repositories = [
		{ id: "docs", name: "Settings Docs", path: "C:\\Dev\\Settings Docs" },
		{ id: "work", name: "Settings", path: "C:\\Work\\Settings" },
		{ id: "home", name: "Settings", path: "/home/équipe/settings" },
	];
	context.isLoadingRepositories = false;
	context.repositoryListError = null;
	context.setCurrentRepositoryId.mockResolvedValue(undefined);
});

it("switches by exact name ahead of prefixes without opening matching commands", () => {
	const { search, key, actions } = setup();
	search("@settings");
	expect(screen.queryByRole("button", { name: /Open Settings/ })).toBeNull();
	expect(screen.getByRole("status")).toHaveTextContent(
		/1 of 3.*Settings.*Work/i,
	);
	key("ArrowDown");
	expect(screen.getByRole("status")).toHaveTextContent(/2 of 3.*équipe/);
	key("Enter");
	expect(context.setCurrentRepositoryId).toHaveBeenCalledExactlyOnceWith(
		"home",
	);
	expect(actions.onOpenSettings).not.toHaveBeenCalled();
	expect(actions.onOpenChange).toHaveBeenCalledWith(false);
});

it("preserves the query when switching modes and accepts mixed path separators", async () => {
	const user = userEvent.setup();
	const { input, search, key, actions } = setup();
	const toggle = screen.getByRole("button", { name: "Repositories only" });
	search("settings");
	await user.click(toggle);
	expect(toggle).toHaveAttribute("aria-pressed", "true");
	expect(input).toHaveFocus();
	expect(input).toHaveValue("@settings");
	await user.click(toggle);
	expect(input).toHaveValue("settings");
	expect(screen.getByRole("button", { name: /Open Settings/ })).toBeEnabled();
	search("@  missing");
	expect(screen.getByText("No matching repositories")).toBeVisible();
	key("Enter");
	expect(actions.onOpenChange).not.toHaveBeenCalled();
	search("@ C:/WORK settings");
	key("Enter");
	expect(context.setCurrentRepositoryId).toHaveBeenCalledExactlyOnceWith(
		"work",
	);
});

it("keeps the selected repository by ID when results reorder and refuses a removed selection", () => {
	const { search, key, renderAgain, actions } = setup();
	search("@");
	key("ArrowDown");
	context.repositories = [...context.repositories].reverse().slice(1);
	renderAgain();
	expect(screen.getByRole("status")).toHaveTextContent(/1 of 2.*Work/);
	context.repositories = context.repositories.slice(1);
	renderAgain();
	key("Enter");
	expect(actions.onOpenChange).not.toHaveBeenCalled();
	expect(context.setCurrentRepositoryId).not.toHaveBeenCalled();
	key("ArrowUp");
	key("Enter");
	expect(context.setCurrentRepositoryId).toHaveBeenCalledExactlyOnceWith(
		"docs",
	);
});

it("ignores IME composition keys, resets on reopening and reports switch failures", async () => {
	const { input, search, key, renderAgain, actions } = setup();
	search("@settings");
	for (const key of ["ArrowUp", "ArrowDown", "Enter"]) {
		expect(fireEvent.keyDown(input, { key, isComposing: true })).toBe(true);
	}
	expect(actions.onOpenChange).not.toHaveBeenCalled();
	context.setCurrentRepositoryId.mockRejectedValueOnce(
		new Error("Tab removed"),
	);
	key("Enter");
	await waitFor(() => expect(toast.error).toHaveBeenCalledWith("Tab removed"));
	renderAgain(false);
	renderAgain();
	expect(screen.getByRole("textbox", { name: "Search commands" })).toHaveValue(
		"",
	);
	expect(
		screen.getByRole("button", { name: "Repositories only" }),
	).toHaveAttribute("aria-pressed", "false");
});

it("shows loading, a recoverable list error and an empty saved list without running a command", async () => {
	context.repositories = [];
	context.isLoadingRepositories = true;
	const { search, key, renderAgain, actions } = setup();
	search("@");
	expect(screen.getByText("Loading repositories…")).toBeVisible();
	context.isLoadingRepositories = false;
	context.repositoryListError = "Cannot load saved repositories";
	renderAgain();
	expect(screen.getByRole("alert")).toHaveTextContent(
		context.repositoryListError,
	);
	context.reloadRepositories.mockRejectedValueOnce(new Error("Still offline"));
	const retry = screen.getByRole("button", { name: "Try again" });
	await userEvent.click(retry);
	expect(context.reloadRepositories).toHaveBeenCalledOnce();
	expect(retry).toBeEnabled();
	context.repositoryListError = null;
	renderAgain();
	expect(screen.getByText("No saved repositories")).toBeVisible();
	key("Enter");
	expect(actions.onOpenChange).not.toHaveBeenCalled();
	expect(context.setCurrentRepositoryId).not.toHaveBeenCalled();
});

it("searches a distant repository without rendering all results", () => {
	context.repositories = Array.from({ length: 1000 }, (_, i) => ({
		id: String(i),
		name: `Harbor ${i}`,
		path: `C:/Work/${i}`,
	}));
	const { search, key } = setup();
	search("@Harbor");
	expect(screen.getByRole("status")).toHaveTextContent(/1 of 1000/);
	expect(
		document.querySelectorAll("[data-command-palette-row]").length,
	).toBeLessThanOrEqual(10);
	key("ArrowUp");
	expect(screen.getByRole("button", { name: /Harbor 999/ })).toBeVisible();
	key("Enter");
	expect(context.setCurrentRepositoryId).toHaveBeenCalledExactlyOnceWith("999");
});
