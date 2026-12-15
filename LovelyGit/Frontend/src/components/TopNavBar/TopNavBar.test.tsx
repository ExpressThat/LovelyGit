// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { TopNavBar } from "./TopNavBar";

vi.mock("../Settings/SettingsDialog", () => ({
	SettingsDialog: () => <button type="button">Settings</button>,
}));
vi.mock("./components/BranchControl", () => ({
	BranchControl: () => <div>Branch</div>,
}));
vi.mock("./components/RemoteActionsControl", () => ({
	RemoteActionsControl: () => <div>Remote</div>,
}));
vi.mock("./components/Tabs", () => ({ Tabs: () => <div>Tabs</div> }));
vi.mock("./components/TerminalActionControl", () => ({
	TerminalActionControl: () => <div>Terminal</div>,
}));

describe("TopNavBar", () => {
	it("opens commit search only when a repository is selected", async () => {
		const user = userEvent.setup();
		const onSearchCommits = vi.fn();
		const view = render(
			<TopNavBar
				currentBranchName="main"
				onBranchChanged={vi.fn()}
				onOpenCommandPalette={vi.fn()}
				onOpenWorkingChanges={vi.fn()}
				onRepositoryChanged={vi.fn()}
				onSearchCommits={onSearchCommits}
				onSettingsIntent={vi.fn()}
				repositoryId="repo"
				settingsOpen={false}
				onSettingsOpenChange={vi.fn()}
				workingChangesCount={0}
			/>,
		);
		const search = screen.getByRole("button", { name: "Search commits" });
		const changes = screen.getByRole("button", {
			name: "Open working changes",
		});
		expect(changes).toBeEnabled();
		await user.click(search);
		expect(onSearchCommits).toHaveBeenCalledOnce();

		view.rerender(
			<TopNavBar
				currentBranchName={null}
				onBranchChanged={vi.fn()}
				onOpenCommandPalette={vi.fn()}
				onOpenWorkingChanges={vi.fn()}
				onRepositoryChanged={vi.fn()}
				onSearchCommits={onSearchCommits}
				onSettingsIntent={vi.fn()}
				repositoryId={null}
				settingsOpen={false}
				onSettingsOpenChange={vi.fn()}
				workingChangesCount={0}
			/>,
		);
		expect(search).toBeDisabled();
		expect(changes).toBeDisabled();
	});

	it("moves toolbar groups onto a second row at narrow widths", () => {
		const view = render(
			<TopNavBar
				currentBranchName="main"
				onBranchChanged={vi.fn()}
				onOpenCommandPalette={vi.fn()}
				onOpenWorkingChanges={vi.fn()}
				onRepositoryChanged={vi.fn()}
				onSearchCommits={vi.fn()}
				onSettingsIntent={vi.fn()}
				onSettingsOpenChange={vi.fn()}
				repositoryId="repo"
				settingsOpen={false}
				workingChangesCount={0}
			/>,
		);

		expect(view.container.querySelector("header > div:last-child")).toHaveClass(
			"max-[760px]:grid-rows-2",
			"max-[760px]:h-20",
		);
	});

	it("preloads settings on pointer or keyboard intent", async () => {
		const user = userEvent.setup();
		const onSettingsIntent = vi.fn();
		render(
			<TopNavBar
				currentBranchName="main"
				onBranchChanged={vi.fn()}
				onOpenCommandPalette={vi.fn()}
				onOpenWorkingChanges={vi.fn()}
				onRepositoryChanged={vi.fn()}
				onSearchCommits={vi.fn()}
				onSettingsIntent={onSettingsIntent}
				onSettingsOpenChange={vi.fn()}
				repositoryId="repo"
				settingsOpen={false}
				workingChangesCount={0}
			/>,
		);
		const settings = screen.getByRole("button", { name: "Open settings" });

		await user.hover(settings);
		expect(onSettingsIntent).toHaveBeenCalledOnce();
		await user.tab();
		settings.focus();
		expect(onSettingsIntent).toHaveBeenCalledTimes(2);
	});
});
