// @vitest-environment jsdom
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { sendRequestWithResponse } from "@/lib/commands";
import { clearRepositoryRefsCache } from "@/lib/repositoryRefsCache";
import { StashDialog } from "./StashDialog";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));

const send = vi.mocked(sendRequestWithResponse);
const stash = {
	commitHash: "c".repeat(40),
	createdAtUnixSeconds: null,
	selector: "stash@{0}",
	message: "Editor shortcuts",
};
const moved = { ...stash, selector: "stash@{1}" };
const newest = { ...stash, commitHash: "d".repeat(40), message: "Newer work" };
const partial = {
	appliedWarning:
		"The stash was already applied. Git could not lock the stash ref.",
	selectionChanged: false,
	stashes: null,
};

describe("restored work with incomplete stash cleanup", () => {
	beforeEach(() => {
		clearRepositoryRefsCache();
		send.mockReset();
		send.mockResolvedValueOnce({ refs: [], stashes: [stash] });
	});

	it.each([
		"Pop",
		"Branch from",
	])("blocks a second %s and lets the user inspect or delete the exact moved entry", async (operation) => {
		const user = userEvent.setup();
		const changed = vi.fn();
		send
			.mockResolvedValueOnce(partial)
			.mockRejectedValueOnce(new Error("Drive offline"))
			.mockResolvedValueOnce({ refs: [], stashes: [newest, moved] })
			.mockResolvedValueOnce({ selectionChanged: false, stashes: [newest] });
		render(
			<StashDialog
				canCreate
				onRepositoryChanged={changed}
				repositoryId="repo"
			/>,
		);
		await user.click(screen.getByRole("button", { name: "Stash" }));
		await user.click(
			await screen.findByRole("button", { name: `${operation} stash@{0}` }),
		);
		if (operation === "Branch from") {
			await user.type(
				await screen.findByRole("textbox", { name: "Branch name" }),
				"recover",
			);
			await user.click(
				screen.getByRole("button", { name: "Create and restore" }),
			);
		}
		expect(await screen.findByRole("alert")).toHaveTextContent(
			"already applied",
		);
		expect(changed).toHaveBeenCalledOnce();
		expect(send).toHaveBeenCalledTimes(2);
		expect(screen.queryByRole("button", { name: "Pop stash@{0}" })).toBeNull();
		expect(
			screen.getByRole("button", { name: "Stash changes" }),
		).toBeDisabled();
		const reload = screen.getByRole("button", { name: "Reload saved stashes" });
		await waitFor(() => expect(reload).toHaveFocus());
		const details = screen.getByRole("button", { name: "Git details" });
		await user.tab();
		await user.tab();
		expect(details).toHaveFocus();
		await user.keyboard("{Enter}");
		expect(details).toHaveAttribute("aria-expanded", "true");
		expect(screen.getByText(partial.appliedWarning)).toBeVisible();
		await user.keyboard(" ");
		expect(details).toHaveAttribute("aria-expanded", "false");
		expect(screen.getByText(partial.appliedWarning)).not.toBeVisible();
		await user.tab({ shift: true });
		await user.tab({ shift: true });
		expect(reload).toHaveFocus();
		await user.keyboard("{Enter}");
		expect(await screen.findByRole("alert")).toHaveTextContent("Drive offline");
		expect(screen.queryByRole("article")).toBeNull();
		await user.click(reload);
		expect(
			await screen.findByRole("button", { name: "Pop stash@{0}" }),
		).toBeEnabled();
		for (const label of ["Pop", "Apply", "Branch from"]) {
			const button = screen.getByRole("button", { name: `${label} stash@{1}` });
			expect(button).toBeDisabled();
			await user.click(button);
		}
		expect(screen.getByText("Already applied")).toBeVisible();
		expect(
			screen.getByRole("button", { name: "Inspect stash@{1}" }),
		).toBeEnabled();
		await user.click(screen.getByRole("button", { name: "Delete stash@{1}" }));
		await user.click(screen.getByRole("button", { name: "Delete stash" }));
		await waitFor(() => expect(changed).toHaveBeenCalledTimes(2));
		expect(send).toHaveBeenCalledTimes(5);
		expect(send).toHaveBeenLastCalledWith(
			expect.objectContaining({
				commandType: "ManageStash",
				arguments: expect.objectContaining({
					action: "Drop",
					selector: moved.selector,
					expectedCommitHash: stash.commitHash,
				}),
			}),
			expect.any(Object),
		);
		expect(screen.queryByText("Already applied")).toBeNull();
		expect(screen.getByText("Newer work")).toBeVisible();
	});
});
