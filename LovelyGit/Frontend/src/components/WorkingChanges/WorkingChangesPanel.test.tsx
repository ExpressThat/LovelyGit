// @vitest-environment jsdom

import {
	act,
	fireEvent,
	render,
	screen,
	waitFor,
} from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { sendRequestWithResponse } from "@/lib/commands";
import { emptyResponse, file, response } from "@/test/workingChangesPanel";
import { WorkingChangesPanel } from "./WorkingChangesPanel";

vi.mock("@/lib/commands", async (importOriginal) => ({
	...(await importOriginal<typeof import("@/lib/commands")>()),
	sendRequestWithResponse: vi.fn(),
}));

describe("WorkingChangesPanel optimistic index state", () => {
	beforeEach(() => {
		vi.clearAllMocks();
		vi.stubGlobal(
			"requestAnimationFrame",
			vi.fn((callback: FrameRequestCallback) => {
				callback(0);
				return 1;
			}),
		);
	});
	afterEach(() => {
		vi.unstubAllGlobals();
		vi.restoreAllMocks();
	});

	it("counts a partially staged path once in each group", () => {
		vi.spyOn(HTMLElement.prototype, "offsetHeight", "get").mockReturnValue(240);
		const changes = response();
		changes.staged = [file("Staged")];
		changes.totalCount = 2;
		render(
			<WorkingChangesPanel
				{...createProps(async () => {})}
				changes={changes}
				totalCount={2}
			/>,
		);
		expect(screen.getByText("2 changes")).toBeVisible();
		expect(screen.getAllByText("file.ts")).toHaveLength(2);
		expect(screen.getByRole("button", { name: "Stage file.ts" })).toBeEnabled();
		expect(
			screen.getByRole("button", { name: "Unstage file.ts" }),
		).toBeEnabled();
	});

	it("announces commit errors in the working changes panel", () => {
		const props = createProps(() => Promise.resolve());
		render(
			<WorkingChangesPanel
				{...props}
				changes={response()}
				error="Check history before retrying."
			/>,
		);
		expect(screen.getByRole("alert")).toHaveTextContent(
			"Check history before retrying.",
		);
	});

	it("starts with the commit composer collapsed and expands on demand", () => {
		const changes = response();
		changes.staged = [file("Staged")];
		changes.unstaged = [];
		render(
			<WorkingChangesPanel
				{...createProps(() => Promise.resolve())}
				changes={changes}
			/>,
		);

		const composer = screen.getByRole("button", {
			name: /Commit staged changes/,
		});
		expect(screen.queryByLabelText("Commit title")).toBeNull();
		fireEvent.click(composer);
		expect(screen.getByLabelText("Commit title")).toBeVisible();
	});

	it("pins conflicts and withholds the commit composer during a merge", () => {
		const changes = response();
		changes.unmerged = [file("Unmerged")];
		render(
			<WorkingChangesPanel
				{...createProps(() => Promise.resolve())}
				changes={changes}
			/>,
		);

		expect(
			screen.getByRole("heading", { name: "Conflicts (1)" }),
		).toBeVisible();
		expect(
			screen.queryByRole("button", { name: /Commit staged changes/ }),
		).toBeNull();
	});

	it("keeps a staged preview when an intermediate status event replaces the parent response", async () => {
		const command = deferred<unknown>();
		const refresh = deferred<void>();
		vi.mocked(sendRequestWithResponse).mockReturnValue(command.promise);
		const props = createProps(() => refresh.promise);
		const view = render(
			<WorkingChangesPanel {...props} changes={response()} />,
		);

		fireEvent.click(screen.getByRole("button", { name: "Stage all changes" }));
		expect(
			screen.getByRole("heading", { name: "Staged files (1)" }),
		).toBeTruthy();
		expect(
			view.container.querySelector("[data-working-changes-panel]"),
		).toHaveAttribute("aria-busy", "true");

		view.rerender(<WorkingChangesPanel {...props} changes={response()} />);
		expect(
			screen.getByRole("heading", { name: "Staged files (1)" }),
		).toBeTruthy();
		expect(
			screen.getByRole("heading", { name: "Unstaged files (0)" }),
		).toBeTruthy();

		await act(async () => command.resolve(undefined));
		expect(props.onRefresh).toHaveBeenCalledOnce();
		await act(async () => refresh.resolve());
	});

	it("disables mutations while untracked discovery completes", () => {
		const changes = response();
		changes.isComplete = false;
		render(
			<WorkingChangesPanel
				{...createProps(() => Promise.resolve())}
				changes={changes}
			/>,
		);

		expect(
			screen.getByRole("button", { name: "Stage all changes" }),
		).toBeDisabled();
		expect(screen.getByText("Finding untracked files…")).toBeVisible();
	});

	it("releases a successful stash preview after authoritative refresh", async () => {
		const refresh = deferred<void>();
		vi.mocked(sendRequestWithResponse)
			.mockResolvedValueOnce({ refs: [], stashes: [] })
			.mockResolvedValueOnce({
				stashes: [
					{
						commitHash: "abc",
						createdAtUnixSeconds: 1,
						message: "saved",
						selector: "stash@{0}",
					},
				],
			});
		const props = createProps(() => Promise.resolve());
		props.onCommitSuccess.mockReturnValue(refresh.promise);
		const view = render(
			<WorkingChangesPanel {...props} changes={response()} />,
		);
		fireEvent.click(screen.getByRole("button", { name: "Stash" }));
		await waitFor(() =>
			expect(screen.getByText("Changes to stash")).toBeVisible(),
		);

		fireEvent.click(screen.getByRole("button", { name: "Stash changes" }));
		await waitFor(() => expect(screen.getByText("0 changes")).toBeVisible());

		view.rerender(<WorkingChangesPanel {...props} changes={emptyResponse()} />);
		await act(async () => refresh.resolve());
		view.rerender(<WorkingChangesPanel {...props} changes={response()} />);
		expect(screen.getByText("1 change")).toBeVisible();
	});

	it("releases a stash preview when authoritative refresh fails", async () => {
		const refresh = deferred<void>();
		vi.mocked(sendRequestWithResponse)
			.mockResolvedValueOnce({ refs: [], stashes: [] })
			.mockResolvedValueOnce({ stashes: [] });
		const props = createProps(() => Promise.resolve());
		props.onCommitSuccess.mockReturnValue(refresh.promise);
		const view = render(
			<WorkingChangesPanel {...props} changes={response()} />,
		);
		fireEvent.click(screen.getByRole("button", { name: "Stash" }));
		await waitFor(() =>
			expect(screen.getByText("Changes to stash")).toBeVisible(),
		);

		fireEvent.click(screen.getByRole("button", { name: "Stash changes" }));
		await waitFor(() => expect(screen.getByText("0 changes")).toBeVisible());

		refresh.reject(new Error("refresh unavailable"));
		await waitFor(() => expect(screen.getByText("1 change")).toBeVisible());
		view.rerender(<WorkingChangesPanel {...props} changes={response()} />);
		expect(screen.getByText("1 change")).toBeVisible();
	});
});

function createProps(onRefresh: () => Promise<void>) {
	return {
		error: null,
		isLoading: false,
		onCommitSuccess: vi.fn(),
		onOpenFileBlame: vi.fn(),
		onOpenFileHistory: vi.fn(),
		onRefresh: vi.fn(onRefresh),
		onSelectFile: vi.fn(),
		repositoryId: "repo",
		totalCount: 1,
	};
}

function deferred<T>() {
	let resolve!: (value: T) => void;
	let reject!: (error: Error) => void;
	const promise = new Promise<T>((complete, fail) => {
		resolve = complete;
		reject = fail;
	});
	return { promise, reject, resolve };
}
