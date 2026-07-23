// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { PatchApplyControl } from "./PatchApplyControl";
import { RemoteActionsControl } from "./RemoteActionsControl";
import { RemoteWebActionControl } from "./RemoteWebActionControl";
import { TerminalActionControl } from "./TerminalActionControl";

vi.mock("./usePatchApply", () => ({
	usePatchApply: () => ({
		applyPatch: vi.fn(),
		choosePatch: vi.fn(),
		isApplying: false,
		isSelecting: false,
		preview: null,
		reverse: false,
		setPreview: vi.fn(),
		setReverse: vi.fn(),
		setStageChanges: vi.fn(),
		stageChanges: false,
	}),
}));
vi.mock("@/lib/settings/settingsStore", () => ({
	setSetting: vi.fn(),
	useSetting: () => "Fetch",
}));
vi.mock("./useRemoteSyncStatus", () => ({
	useRemoteSyncStatus: () => ({
		reload: vi.fn(),
		status: null,
	}),
}));

describe("responsive repository toolbar controls", () => {
	it("hides only visible labels while preserving accessible names", () => {
		render(
			<>
				<PatchApplyControl onApplied={vi.fn()} repositoryId="repo" />
				<TerminalActionControl repositoryId="repo" />
				<RemoteWebActionControl repositoryId="repo" />
			</>,
		);

		for (const label of ["Apply patch", "Terminal", "Remote"]) {
			expect(screen.getByText(label)).toHaveClass("max-[1100px]:sr-only");
		}
		expect(screen.getByRole("button", { name: "Apply patch" })).toBeEnabled();
		expect(
			screen.getByRole("button", { name: "Open terminal at repository" }),
		).toBeEnabled();
		expect(
			screen.getByRole("button", {
				name: "Open repository on remote website",
			}),
		).toBeEnabled();
	});

	it("compacts fetch and push without removing their names", () => {
		render(
			<RemoteActionsControl
				currentBranchName="main"
				onRepositoryChanged={vi.fn()}
				repositoryId="repo"
			/>,
		);

		expect(screen.getByText("Fetch")).toHaveClass("max-[1100px]:sr-only");
		expect(screen.getByText("Push")).toHaveClass("max-[1100px]:sr-only");
		expect(screen.getByRole("button", { name: "Fetch all" })).toHaveAttribute(
			"title",
			"Fetch all",
		);
		expect(screen.getByRole("button", { name: "Push" })).toHaveAttribute(
			"title",
			"Push",
		);
	});
});
