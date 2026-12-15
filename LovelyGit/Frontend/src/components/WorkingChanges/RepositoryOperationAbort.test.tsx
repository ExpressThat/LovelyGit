// @vitest-environment jsdom
import { act, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { isNativeMessageTypeWithResponse } from "@/generated/native-message-contracts";
import { sendRequestWithResponse } from "@/lib/commands";
import { toast } from "@/lib/toast";
import { deferred } from "@/test/remoteSync";
import { RepositoryOperationBanner } from "./RepositoryOperationBanner";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/toast", () => ({
	toast: {
		loading: vi.fn(() => "progress"),
		dismiss: vi.fn(),
		error: vi.fn(),
		success: vi.fn(),
		warning: vi.fn(),
	},
}));

const send = vi.mocked(sendRequestWithResponse);
const merge = { operation: "Merge" as const, operationId: "first" };
const empty = { operation: null, operationId: null };

function setup() {
	const props = {
		conflictCount: 0,
		repositoryId: "repo",
		workingTreeCount: 1,
		workingTreeRevision: null,
		onRefresh: vi.fn(),
		onRepositoryChanged: vi.fn(),
	};
	const user = userEvent.setup();
	const view = render(<RepositoryOperationBanner {...props} />);
	const open = async () => {
		await user.click(
			await screen.findByRole("button", { name: "Abort merge" }),
		);
		const dialog = within(await screen.findByRole("alertdialog"));
		return {
			dialog,
			confirm: () =>
				user.click(dialog.getByRole("button", { name: "Abort merge" })),
		};
	};
	return { props, user, open, ...view };
}

describe("repository operation lifecycle", () => {
	beforeEach(() => {
		vi.clearAllMocks();
		send.mockReset().mockResolvedValue(merge);
	});

	it("requires a real native response and keeps cancellation safe", async () => {
		expect(isNativeMessageTypeWithResponse("AbortRepositoryOperation")).toBe(
			true,
		);
		const { user, open, props } = setup();
		const { dialog } = await open();
		await waitFor(() =>
			expect(
				dialog.getByRole("button", { name: "Keep resolving" }),
			).toHaveFocus(),
		);
		await user.keyboard("{Escape}");
		await waitFor(() => expect(screen.queryByRole("alertdialog")).toBeNull());
		expect(send).toHaveBeenCalledOnce();
		expect(props.onRefresh).not.toHaveBeenCalled();
		expect(screen.getByRole("status")).toHaveTextContent("Merge in progress");
	});

	it("waits for Git, shows lock failure inside the dialog and retries the same operation", async () => {
		const { user, open, props } = setup();
		const { dialog, confirm } = await open();
		const first = deferred<never>();
		send.mockReturnValueOnce(first.promise);
		await confirm();
		expect(send).toHaveBeenLastCalledWith(
			{
				commandType: "AbortRepositoryOperation",
				arguments: {
					repositoryId: "repo",
					operation: "Merge",
					expectedOperationId: "first",
				},
			},
			expect.anything(),
		);
		expect(dialog.getByRole("button", { name: "Aborting" })).toBeDisabled();
		await user.keyboard("{Escape}");
		expect(screen.getByRole("alertdialog")).toBeVisible();
		expect(toast.success).not.toHaveBeenCalled();
		expect(props.onRefresh).not.toHaveBeenCalled();
		await act(async () => first.reject(new Error("index.lock exists")));
		expect(await dialog.findByRole("alert")).toHaveTextContent(
			"index.lock exists",
		);
		await waitFor(() =>
			expect(dialog.getByRole("button", { name: "Abort merge" })).toBeEnabled(),
		);
		expect(props.onRefresh).not.toHaveBeenCalled();
		expect(
			dialog.getByRole("button", { name: "Keep resolving" }),
		).toHaveFocus();
		send.mockResolvedValueOnce({}).mockResolvedValue(empty);
		await confirm();
		await waitFor(() => expect(screen.queryByRole("alertdialog")).toBeNull());
		expect(screen.queryByRole("status")).toBeNull();
		expect(toast.success).toHaveBeenCalledWith(
			"Merge aborted",
			expect.anything(),
		);
		expect(props.onRefresh).toHaveBeenCalledOnce();
		expect(props.onRepositoryChanged).toHaveBeenCalledOnce();
	});

	it("closes a confirmation if another merge replaces the first", async () => {
		const { open, props, rerender } = setup();
		await open();
		send.mockResolvedValue({ ...merge, operationId: "next" });
		rerender(<RepositoryOperationBanner {...props} workingTreeCount={2} />);
		await waitFor(() => expect(screen.queryByRole("alertdialog")).toBeNull());
		expect(screen.getByRole("alert")).toHaveTextContent(/operation changed/i);
		expect(props.onRefresh).not.toHaveBeenCalled();
		expect(
			send.mock.calls.every(
				([c]) => c.commandType === "GetRepositoryOperationState",
			),
		).toBe(true);
	});

	it("ignores late state from another repository or previous revision", async () => {
		const late = deferred<typeof merge>();
		send.mockReturnValueOnce(late.promise).mockResolvedValue(empty);
		const { props, rerender } = setup();
		rerender(<RepositoryOperationBanner {...props} repositoryId="other" />);
		await act(async () => late.resolve(merge));
		expect(screen.queryByRole("status")).toBeNull();
		expect(screen.queryByRole("button")).toBeNull();
	});

	it("offers only retry when the state is unavailable", async () => {
		send.mockRejectedValueOnce(new Error("Repository is offline"));
		const { user } = setup();
		expect(await screen.findByRole("alert")).toHaveTextContent(
			"Repository is offline",
		);
		expect(screen.queryByRole("status")).toBeNull();
		await user.click(
			screen.getByRole("button", { name: "Retry operation check" }),
		);
		expect(await screen.findByRole("status")).toHaveTextContent(
			"Merge in progress",
		);
	});

	it("never reports an acknowledged abort as failed when refresh fails", async () => {
		const { open, props } = setup();
		const { confirm } = await open();
		send.mockResolvedValueOnce({}).mockResolvedValue(empty);
		props.onRefresh.mockRejectedValueOnce(new Error("Offline"));
		await confirm();
		expect(await screen.findByRole("alert")).toHaveTextContent(
			/merge aborted.*refresh.*Offline/i,
		);
		expect(toast.error).not.toHaveBeenCalled();
		expect(screen.queryByRole("button", { name: "Abort merge" })).toBeNull();
	});

	it("does not retry an ambiguous timeout or report success", async () => {
		const { open, props } = setup();
		const { confirm } = await open();
		send.mockRejectedValueOnce(
			new Error("Timed out waiting for 'AbortRepositoryOperation' response."),
		);
		await confirm();
		expect(await screen.findByRole("alert")).toHaveTextContent(
			/may still be running/i,
		);
		expect(
			send.mock.calls.filter(
				([c]) => c.commandType === "AbortRepositoryOperation",
			),
		).toHaveLength(1);
		expect(toast.success).not.toHaveBeenCalled();
		expect(props.onRefresh).not.toHaveBeenCalled();
	});
});
