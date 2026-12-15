// @vitest-environment jsdom

import { act, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, expect, it, vi } from "vitest";
import {
	RepositoryProvider,
	useRepositoryContext,
} from "@/lib/repositoryContext";
import {
	clearRepositoryRefsCache,
	getCachedRepositoryRefs,
	setCachedRepositoryRefs,
} from "@/lib/repositoryRefsCache";
import { RecentRepositories } from "./RecentRepositories";

const mocks = vi.hoisted(() => ({ send: vi.fn(), save: vi.fn() }));
vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: mocks.send }));
vi.mock("@/lib/settings/settingsStore", () => ({
	initSettingsStore: vi.fn(),
	useSetting: () => "harbor",
	setSetting: mocks.save,
}));

const harbor = { id: "harbor", name: "Harbor", path: "Z:/Harbor" };
const ridge = { id: "ridge", name: "Ridge", path: "Z:/Ridge" };

function Controls() {
	const {
		reloadRepositories,
		reconcileRepository,
		reconcileMovedRepository,
		reconcileRepositoryRemoval,
		currentRepositoryId,
	} = useRepositoryContext();
	return (
		<>
			<span data-testid="selection">{currentRepositoryId}</span>
			<button
				type="button"
				onClick={() => void reloadRepositories().catch(() => undefined)}
			>
				Reload
			</button>
			<button type="button" onClick={() => reconcileRepository(ridge)}>
				Add Ridge
			</button>
			<button
				type="button"
				onClick={() =>
					reconcileMovedRepository({ ...harbor, path: "Z:/Moved" }, harbor.path)
				}
			>
				Move Harbor
			</button>
			<button
				type="button"
				onClick={() => reconcileRepositoryRemoval(harbor.id)}
			>
				Forget Harbor
			</button>
			<RecentRepositories />
		</>
	);
}

function setup() {
	render(
		<RepositoryProvider>
			<Controls />
		</RepositoryProvider>,
	);
	return userEvent.setup();
}

function pendingList() {
	let resolve!: (value: unknown) => void;
	let reject!: (reason: Error) => void;
	const promise = new Promise((accept, fail) => {
		resolve = accept;
		reject = fail;
	});
	mocks.send.mockReturnValueOnce(promise);
	return { resolve, reject };
}

beforeEach(() => {
	vi.resetAllMocks();
	clearRepositoryRefsCache();
});

it("drops stale branch data when a saved folder is recreated or removed", async () => {
	mocks.send.mockResolvedValueOnce({ repositories: [harbor, ridge] });
	const user = setup();
	await screen.findByTitle("Z:/Ridge");
	const cached = {
		currentBranchName: "deleted",
		refs: [],
		compactRefsGzipBase64: null,
		branchUpstreams: [],
		isTagLimitReached: false,
		remotePrefixes: [],
		stashes: [],
		tagLimit: 100,
		worktrees: [],
	};
	setCachedRepositoryRefs(ridge.id, cached);
	setCachedRepositoryRefs(harbor.id, cached);
	await user.click(screen.getByRole("button", { name: "Add Ridge" }));
	expect(screen.getByText("2 of 2")).toBeVisible();
	expect(getCachedRepositoryRefs(ridge.id)).toBeNull();
	expect(getCachedRepositoryRefs(harbor.id)).toBe(cached);
	await user.click(screen.getByRole("button", { name: "Forget Harbor" }));
	expect(getCachedRepositoryRefs(harbor.id)).toBeNull();
	expect(screen.getByText("1 of 1")).toBeVisible();
});

it("preserves a move over an older list read without switching the selected ID", async () => {
	mocks.send.mockResolvedValueOnce({ repositories: [harbor, ridge] });
	const user = setup();
	await screen.findByTitle(harbor.path);
	const pending = pendingList();
	await user.click(screen.getByRole("button", { name: "Reload" }));
	await user.click(screen.getByRole("button", { name: "Move Harbor" }));
	await act(async () => pending.resolve({ repositories: [harbor, ridge] }));
	expect(screen.getByTitle("Z:/Moved")).toBeVisible();
	expect(screen.getByTitle(ridge.path)).toBeVisible();
	expect(screen.queryByTitle(harbor.path)).toBeNull();
	expect(screen.getByTestId("selection")).toHaveTextContent("harbor");
	expect(mocks.save).not.toHaveBeenCalled();
});

it("never brings back a forgotten tab on late move completion", async () => {
	mocks.send.mockResolvedValueOnce({ repositories: [harbor, ridge] });
	const user = setup();
	await screen.findByTitle(harbor.path);
	const pending = pendingList();
	await user.click(screen.getByRole("button", { name: "Reload" }));
	await user.click(screen.getByRole("button", { name: "Forget Harbor" }));
	await user.click(screen.getByRole("button", { name: "Move Harbor" }));
	await act(async () => pending.resolve({ repositories: [harbor, ridge] }));
	expect(screen.getByText("1 of 1")).toBeVisible();
	expect(screen.getByTitle(ridge.path)).toBeVisible();
	expect(screen.queryByTitle("Z:/Moved")).toBeNull();
	expect(screen.queryByTitle(harbor.path)).toBeNull();
});

it("reports loading and failure, retains the saved selection, and recovers on retry", async () => {
	const first = pendingList();
	const user = setup();
	expect(screen.getByRole("status")).toHaveTextContent(/Loading/);
	await act(async () => first.reject(new Error("Database offline")));
	expect(screen.getByRole("alert")).toHaveTextContent("Database offline");
	expect(screen.getByTestId("selection")).toHaveTextContent("harbor");
	expect(mocks.save).not.toHaveBeenCalled();
	const retry = pendingList();
	await user.click(
		screen.getByRole("button", { name: "Retry loading repositories" }),
	);
	expect(
		screen.getByRole("button", { name: "Retry loading repositories" }),
	).toBeDisabled();
	await act(async () => retry.resolve({ repositories: [harbor] }));
	expect(screen.getByTitle("Z:/Harbor")).toBeVisible();
	expect(screen.queryByRole("alert")).toBeNull();
	expect(mocks.save).not.toHaveBeenCalled();
});

it("retains the last usable list if an updated payload is invalid", async () => {
	mocks.send
		.mockResolvedValueOnce({ repositories: [harbor] })
		.mockResolvedValueOnce({ repositories: null });
	const user = setup();
	await screen.findByTitle("Z:/Harbor");
	await user.click(screen.getByRole("button", { name: "Reload" }));
	expect(await screen.findByRole("alert")).toHaveTextContent(
		/repository list/i,
	);
	expect(screen.getByTitle("Z:/Harbor")).toBeVisible();
	expect(mocks.save).not.toHaveBeenCalled();
});

it("ignores a late error from an older list request", async () => {
	const old = pendingList();
	const user = setup();
	const current = pendingList();
	await user.click(screen.getByRole("button", { name: "Reload" }));
	await act(async () => current.resolve({ repositories: [harbor] }));
	await act(async () => old.reject(new Error("Outdated failure")));
	expect(screen.queryByRole("alert")).toBeNull();
	expect(screen.getByTitle("Z:/Harbor")).toBeVisible();
});

it("ignores an old successful response after a newer request finishes", async () => {
	const old = pendingList();
	const user = setup();
	const current = pendingList();
	await user.click(screen.getByRole("button", { name: "Reload" }));
	await act(async () => current.resolve({ repositories: [harbor] }));
	await act(async () => old.resolve({ repositories: [ridge] }));
	expect(screen.getByTitle("Z:/Harbor")).toBeVisible();
	expect(screen.queryByTitle("Z:/Ridge")).toBeNull();
	expect(mocks.save).not.toHaveBeenCalled();
});

it("preserves completed additions and removals when an in-flight snapshot arrives", async () => {
	const pending = pendingList();
	const user = setup();
	await user.click(screen.getByRole("button", { name: "Add Ridge" }));
	await user.click(screen.getByRole("button", { name: "Forget Harbor" }));
	await act(async () => pending.resolve({ repositories: [harbor] }));
	expect(screen.getByTitle("Z:/Ridge")).toBeVisible();
	expect(screen.queryByTitle("Z:/Harbor")).toBeNull();
	expect(mocks.save).toHaveBeenCalledWith("CurrentGitRepositoryId", null);
});
