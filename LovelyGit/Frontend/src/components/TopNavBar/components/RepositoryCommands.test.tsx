// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { sendRequestWithResponse } from "@/lib/commands";
import { RemoteWebActionControl } from "./RemoteWebActionControl";
import {
	openRemoteWebResource,
	revealKnownRepository,
} from "./RepositoryCommands";

const toast = vi.hoisted(() => ({ error: vi.fn(), success: vi.fn() }));

vi.mock("@/lib/toast", () => ({ toast }));
vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));

describe("remote website commands", () => {
	beforeEach(() => vi.clearAllMocks());

	it("opens a typed remote resource", async () => {
		vi.mocked(sendRequestWithResponse).mockResolvedValueOnce({});

		await openRemoteWebResource("repo", "Commit", "abc123");

		expect(sendRequestWithResponse).toHaveBeenCalledWith({
			arguments: {
				knownRepositoryId: "repo",
				kind: "Commit",
				targetValue: null,
				value: "abc123",
			},
			commandType: "OpenRemoteWebResource",
		});
	});

	it("opens a provider pull-request route with source and target branches", async () => {
		vi.mocked(sendRequestWithResponse).mockResolvedValueOnce({});

		await openRemoteWebResource("repo", "PullRequest", "feature/demo", "main");

		expect(sendRequestWithResponse).toHaveBeenCalledWith({
			arguments: {
				knownRepositoryId: "repo",
				kind: "PullRequest",
				targetValue: "main",
				value: "feature/demo",
			},
			commandType: "OpenRemoteWebResource",
		});
	});

	it("surfaces launch failures and permits a later retry", async () => {
		vi.mocked(sendRequestWithResponse)
			.mockRejectedValueOnce(new Error("No supported remote"))
			.mockResolvedValueOnce({});

		await openRemoteWebResource("repo", "Repository");
		await openRemoteWebResource("repo", "Repository");

		expect(toast.error).toHaveBeenCalledWith("No supported remote");
		expect(sendRequestWithResponse).toHaveBeenCalledTimes(2);
	});

	it("reveals a known repository and surfaces Explorer failures", async () => {
		vi.mocked(sendRequestWithResponse)
			.mockRejectedValueOnce(new Error("Explorer unavailable"))
			.mockResolvedValueOnce({});
		await revealKnownRepository("repo");
		await revealKnownRepository("repo");
		expect(sendRequestWithResponse).toHaveBeenLastCalledWith({
			arguments: { knownRepositoryId: "repo" },
			commandType: "RevealKnownGitRepository",
		});
		expect(toast.error).toHaveBeenCalledWith("Explorer unavailable");
	});

	it("disables the toolbar action without a repository", async () => {
		const user = userEvent.setup();
		const { rerender } = render(<RemoteWebActionControl repositoryId={null} />);
		expect(screen.getByRole("button")).toBeDisabled();

		rerender(<RemoteWebActionControl repositoryId="repo" />);
		await user.click(screen.getByRole("button"));

		expect(sendRequestWithResponse).toHaveBeenCalledWith(
			expect.objectContaining({ commandType: "OpenRemoteWebResource" }),
		);
	});
});
