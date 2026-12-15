// @vitest-environment jsdom

import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { RepositoryUnavailable } from "./RepositoryUnavailable";

const context = vi.hoisted(() => ({
	currentRepository: { id: "id", path: "Z:/projects/harbor" },
	closeRepository: vi.fn(),
	setCurrentRepositoryId: vi.fn(),
}));

vi.mock("@/lib/repositoryContext", () => ({
	useRepositoryContext: () => context,
}));

describe("RepositoryUnavailable", () => {
	beforeEach(() => {
		vi.resetAllMocks();
	});

	it("restores focus when locating a folder is canceled and keeps the old tab", async () => {
		const user = userEvent.setup();
		const retry = vi.fn();
		render(
			<RepositoryUnavailable checking={false} error="Offline" retry={retry} />,
		);
		await user.click(screen.getByRole("button", { name: "Locate folder" }));
		expect(
			screen.getByRole("textbox", { name: "New repository folder" }),
		).toHaveFocus();
		await user.keyboard("{Escape}");
		expect(screen.getByRole("button", { name: "Locate folder" })).toHaveFocus();
		expect(screen.getByText(context.currentRepository.path)).toBeVisible();
		expect(context.closeRepository).not.toHaveBeenCalled();
		expect(context.setCurrentRepositoryId).not.toHaveBeenCalled();
		expect(retry).not.toHaveBeenCalled();
	});

	it("exposes the saved path, keeps checking bounded, and permits leaving without removal", async () => {
		const user = userEvent.setup();
		const retry = vi.fn();
		const view = render(
			<RepositoryUnavailable
				checking={false}
				error="Drive offline"
				retry={retry}
			/>,
		);
		expect(screen.getByRole("alert")).toHaveTextContent("Drive offline");
		await waitFor(() =>
			expect(screen.getByText(context.currentRepository.path)).toBeVisible(),
		);
		await user.click(screen.getByRole("button", { name: "Try again" }));
		expect(retry).toHaveBeenCalledOnce();
		view.rerender(
			<RepositoryUnavailable checking error="Drive offline" retry={retry} />,
		);
		expect(screen.getByRole("button", { name: /Checking/ })).toBeDisabled();
		await user.click(
			screen.getByRole("button", { name: "Open another repository" }),
		);
		expect(context.setCurrentRepositoryId).toHaveBeenCalledWith(null);
		expect(context.closeRepository).not.toHaveBeenCalled();
	});

	it("cancels without mutation and allows retry after a failed removal", async () => {
		const user = userEvent.setup();
		context.closeRepository
			.mockRejectedValueOnce(new Error("Database busy"))
			.mockResolvedValueOnce(undefined);
		render(
			<RepositoryUnavailable
				checking={false}
				error="Offline"
				retry={vi.fn()}
			/>,
		);
		await user.click(screen.getByRole("button", { name: "Remove entry" }));
		expect(screen.getByRole("status")).toHaveTextContent(
			"All files on disk will stay",
		);
		await user.click(screen.getByRole("button", { name: "Cancel" }));
		expect(context.closeRepository).not.toHaveBeenCalled();
		await user.click(screen.getByRole("button", { name: "Remove entry" }));
		await user.click(
			screen.getByRole("button", { name: "Remove from LovelyGit" }),
		);
		expect(await screen.findByText("Database busy")).toBeVisible();
		expect(screen.getByText(context.currentRepository.path)).toBeVisible();
		await user.click(
			screen.getByRole("button", { name: "Remove from LovelyGit" }),
		);
		expect(context.closeRepository).toHaveBeenCalledTimes(2);
		expect(context.closeRepository).toHaveBeenLastCalledWith("id");
		expect(screen.queryByText("Database busy")).toBeNull();
		expect(context.setCurrentRepositoryId).not.toHaveBeenCalled();
	});
});
