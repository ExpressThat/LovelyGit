// @vitest-environment jsdom

import { act, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { sendRequestWithResponse } from "@/lib/commands";
import { deferred } from "@/test/remoteSync";
import { CheckoutTagDialog } from "./CheckoutTagDialog";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
const commitHash = "a761e730".repeat(5);
const review = { commitHash, subject: "Publish the crossing schedule" };

describe("CheckoutTagDialog", () => {
	beforeEach(() => vi.mocked(sendRequestWithResponse).mockReset());

	it("checks out the tag and refreshes only after success", async () => {
		const user = userEvent.setup();
		const onClose = vi.fn();
		const onRepositoryChanged = vi.fn();
		vi.mocked(sendRequestWithResponse)
			.mockResolvedValueOnce(review)
			.mockResolvedValueOnce(undefined);
		render(
			<CheckoutTagDialog
				commitHash={"d".repeat(40)}
				onClose={onClose}
				onRepositoryChanged={onRepositoryChanged}
				repositoryId="repo"
				tagName="v2.0.0"
			/>,
		);

		await waitFor(() => expect(screen.getByText(commitHash)).toBeVisible());
		expect(screen.getByText(review.subject)).toBeVisible();
		expect(sendRequestWithResponse).toHaveBeenCalledWith({
			commandType: "ReviewTagCheckout",
			arguments: {
				repositoryId: "repo",
				tagName: "v2.0.0",
				selectedObjectHash: "d".repeat(40),
			},
		});
		await user.click(screen.getByRole("button", { name: "Checkout detached" }));

		await waitFor(() => expect(onClose).toHaveBeenCalledOnce());
		expect(sendRequestWithResponse).toHaveBeenCalledWith(
			{
				arguments: {
					repositoryId: "repo",
					tagName: "v2.0.0",
					expectedCommitHash: commitHash,
				},
				commandType: "CheckoutTag",
			},
			expect.any(Object),
		);
		expect(onRepositoryChanged).toHaveBeenCalledOnce();
	});

	it("keeps the confirmation open after failure so it can retry", async () => {
		const user = userEvent.setup();
		const onClose = vi.fn();
		const onRepositoryChanged = vi.fn();
		vi.mocked(sendRequestWithResponse)
			.mockResolvedValueOnce(review)
			.mockRejectedValueOnce(new Error("Local changes would be overwritten"))
			.mockResolvedValueOnce(undefined);
		render(
			<CheckoutTagDialog
				commitHash={commitHash}
				onClose={onClose}
				onRepositoryChanged={onRepositoryChanged}
				repositoryId="repo"
				tagName="v2.0.0"
			/>,
		);

		await screen.findByText(commitHash);
		await user.click(screen.getByRole("button", { name: "Checkout detached" }));
		await waitFor(() =>
			expect(sendRequestWithResponse).toHaveBeenCalledTimes(2),
		);
		expect(onClose).not.toHaveBeenCalled();
		expect(onRepositoryChanged).not.toHaveBeenCalled();
		expect(await screen.findByRole("alert")).toHaveTextContent(
			"Local changes would be overwritten",
		);
		expect(screen.getByRole("button", { name: "Cancel" })).toHaveFocus();
		expect(
			screen.getByRole("button", { name: "Checkout detached" }),
		).toBeEnabled();

		await user.click(screen.getByRole("button", { name: "Checkout detached" }));
		await waitFor(() => expect(onClose).toHaveBeenCalledOnce());
		expect(sendRequestWithResponse).toHaveBeenCalledTimes(3);
		expect(screen.queryByRole("alert")).not.toBeInTheDocument();
	});

	it("closes without requesting checkout when cancelled", async () => {
		vi.mocked(sendRequestWithResponse).mockResolvedValueOnce(review);
		const user = userEvent.setup();
		const onClose = vi.fn();
		render(
			<CheckoutTagDialog
				commitHash={commitHash}
				onClose={onClose}
				onRepositoryChanged={vi.fn()}
				repositoryId="repo"
				tagName="v2.0.0"
			/>,
		);

		await user.keyboard("{Escape}");

		await waitFor(() => expect(onClose).toHaveBeenCalledOnce());
		expect(sendRequestWithResponse).toHaveBeenCalledOnce();
		expect(
			vi.mocked(sendRequestWithResponse).mock.calls[0][0].commandType,
		).toBe("ReviewTagCheckout");
	});

	it.each([
		[null, commitHash],
		["repo", "abc123"],
		["repo", "z".repeat(40)],
	])("requires a repository and full commit hash (%s, %s)", async (repositoryId, hash) => {
		const onClose = vi.fn();
		const user = userEvent.setup();
		render(
			<CheckoutTagDialog
				repositoryId={repositoryId}
				tagName="harbor"
				commitHash={hash ?? ""}
				onClose={onClose}
				onRepositoryChanged={vi.fn()}
			/>,
		);
		expect(
			screen.getByRole("button", { name: "Checkout detached" }),
		).toBeDisabled();
		expect(screen.getByRole("alert")).toHaveTextContent(/repository|commit/i);
		await user.click(screen.getByRole("button", { name: "Cancel" }));
		expect(onClose).toHaveBeenCalledOnce();
		expect(sendRequestWithResponse).not.toHaveBeenCalled();
	});

	it("ignores a completion after the review was unmounted by a tab switch", async () => {
		const pending = deferred<undefined>();
		vi.mocked(sendRequestWithResponse)
			.mockResolvedValueOnce(review)
			.mockReturnValueOnce(pending.promise);
		const onClose = vi.fn();
		const onRepositoryChanged = vi.fn();
		const view = render(
			<CheckoutTagDialog
				repositoryId="repo"
				tagName="harbor"
				commitHash={commitHash}
				onClose={onClose}
				onRepositoryChanged={onRepositoryChanged}
			/>,
		);
		await userEvent
			.setup()
			.click(await screen.findByRole("button", { name: "Checkout detached" }));
		expect(await screen.findByRole("status")).toHaveTextContent("Checking out");
		view.unmount();
		await act(async () => pending.resolve(undefined));
		expect(onClose).not.toHaveBeenCalled();
		expect(onRepositoryChanged).not.toHaveBeenCalled();
	});

	it("keeps the reviewed target visible and locks dismissal until Git responds", async () => {
		const user = userEvent.setup();
		const onClose = vi.fn();
		const onRepositoryChanged = vi.fn();
		const pending = deferred<undefined>();
		vi.mocked(sendRequestWithResponse)
			.mockResolvedValueOnce({ ...review, commitHash: "f".repeat(64) })
			.mockReturnValueOnce(pending.promise);
		render(
			<CheckoutTagDialog
				repositoryId="repo"
				tagName="harbor"
				commitHash={"f".repeat(64)}
				onClose={onClose}
				onRepositoryChanged={onRepositoryChanged}
			/>,
		);
		const cancel = screen.getByRole("button", { name: "Cancel" });
		await screen.findByText("f".repeat(64));
		await waitFor(() => expect(cancel).toHaveFocus());
		await user.tab();
		await user.keyboard("{Enter}");
		expect(await screen.findByRole("status")).toHaveTextContent("Checking out");
		await waitFor(() => expect(screen.getByText("f".repeat(64))).toBeVisible());
		expect(cancel).toBeDisabled();
		await user.click(screen.getByRole("button", { name: "Checking out" }));
		await user.keyboard("{Escape}");
		expect(onClose).not.toHaveBeenCalled();
		expect(onRepositoryChanged).not.toHaveBeenCalled();
		expect(sendRequestWithResponse).toHaveBeenCalledTimes(2);
		await act(async () => pending.resolve(undefined));
		await waitFor(() => expect(onClose).toHaveBeenCalledOnce());
		expect(onRepositoryChanged).toHaveBeenCalledOnce();
	});
});
