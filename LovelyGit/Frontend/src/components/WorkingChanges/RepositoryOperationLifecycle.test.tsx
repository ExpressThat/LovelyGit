// @vitest-environment jsdom
import { act, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, expect, it, vi } from "vitest";
import { sendRequestWithResponse } from "@/lib/commands";
import { toast } from "@/lib/toast";
import { deferred } from "@/test/remoteSync";
import { RepositoryOperationBanner } from "./RepositoryOperationBanner";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/toast", () => ({
	toast: {
		loading: vi.fn(() => "busy"),
		dismiss: vi.fn(),
		error: vi.fn(),
		success: vi.fn(),
		warning: vi.fn(),
	},
}));
const send = vi.mocked(sendRequestWithResponse);
const rebase = { operation: "Rebase" as const, operationId: "step-1" };
const empty = { operation: null, operationId: null };
const props = {
	conflictCount: 0,
	workingTreeCount: 1,
	workingTreeRevision: null,
	repositoryId: "one",
	onRefresh: vi.fn(),
	onRepositoryChanged: vi.fn(),
};

beforeEach(() => {
	vi.clearAllMocks();
	send.mockReset().mockResolvedValue(rebase);
});

it("does not let an older revision reopen an operation that ended", async () => {
	const slow = deferred<typeof rebase>();
	send.mockReturnValueOnce(slow.promise).mockResolvedValue(empty);
	const { rerender } = render(<RepositoryOperationBanner {...props} />);
	rerender(<RepositoryOperationBanner {...props} workingTreeCount={2} />);
	await act(async () => slow.resolve(rebase));
	expect(screen.queryByRole("status")).toBeNull();
	expect(screen.queryByRole("button")).toBeNull();
});

it("refuses to expose controls without an operation identity", async () => {
	send.mockResolvedValueOnce({ ...rebase, operationId: null });
	render(<RepositoryOperationBanner {...props} />);
	expect(await screen.findByRole("alert")).toHaveTextContent(
		/could not verify/i,
	);
	expect(screen.queryByRole("button", { name: "Abort rebase" })).toBeNull();
});

it("continues the reviewed step and refreshes even when another conflict pauses Git", async () => {
	const user = userEvent.setup();
	render(<RepositoryOperationBanner {...props} />);
	const resume = await screen.findByRole("button", { name: "Continue rebase" });
	send
		.mockResolvedValueOnce({
			isCompleted: false,
			operation: "Rebase",
			message: "Another conflict",
		})
		.mockResolvedValue({ ...rebase, operationId: "step-2" });
	await user.click(resume);
	expect(send).toHaveBeenCalledWith(
		{
			commandType: "ContinueRepositoryOperation",
			arguments: {
				operation: "Rebase",
				expectedOperationId: "step-1",
				repositoryId: "one",
			},
		},
		expect.anything(),
	);
	expect(toast.warning).toHaveBeenCalledWith(
		"Rebase paused again",
		expect.objectContaining({ description: "Another conflict" }),
	);
	expect(props.onRefresh).toHaveBeenCalledOnce();
	const next = await screen.findByRole("button", { name: "Continue rebase" });
	send
		.mockResolvedValueOnce({
			isCompleted: true,
			operation: null,
			message: null,
		})
		.mockResolvedValue(empty);
	await user.click(next);
	expect(send).toHaveBeenCalledWith(
		expect.objectContaining({
			arguments: expect.objectContaining({ expectedOperationId: "step-2" }),
		}),
		expect.anything(),
	);
	await waitFor(() => expect(screen.queryByRole("status")).toBeNull());
	expect(props.onRepositoryChanged).toHaveBeenCalledTimes(2);
	expect(toast.success).toHaveBeenCalledWith(
		"Rebase completed",
		expect.anything(),
	);
});

it("keeps the resolution when Git refuses to continue", async () => {
	const user = userEvent.setup();
	render(<RepositoryOperationBanner {...props} />);
	const resume = await screen.findByRole("button", { name: "Continue rebase" });
	send.mockRejectedValueOnce(new Error("Resolve the remaining conflict"));
	await user.click(resume);
	expect(await screen.findByRole("alert")).toHaveTextContent(
		"Resolve the remaining conflict",
	);
	expect(resume).toBeEnabled();
	expect(props.onRefresh).not.toHaveBeenCalled();
	expect(toast.success).not.toHaveBeenCalled();
});

it("cannot announce success after an unacknowledged abort", async () => {
	const user = userEvent.setup();
	render(<RepositoryOperationBanner {...props} />);
	await user.click(await screen.findByRole("button", { name: "Abort rebase" }));
	const dialog = within(await screen.findByRole("alertdialog"));
	send.mockResolvedValueOnce(undefined);
	await user.click(dialog.getByRole("button", { name: "Abort rebase" }));
	expect(await dialog.findByRole("alert")).toHaveTextContent(
		/did not acknowledge/,
	);
	expect(toast.success).not.toHaveBeenCalled();
	expect(props.onRepositoryChanged).not.toHaveBeenCalled();
});

it("disowns pending callbacks on tab change without sending a second abort", async () => {
	const user = userEvent.setup();
	const { rerender } = render(<RepositoryOperationBanner {...props} />);
	await user.click(await screen.findByRole("button", { name: "Abort rebase" }));
	const pending = deferred<object>();
	send.mockReturnValueOnce(pending.promise).mockResolvedValue(empty);
	await user.click(
		within(await screen.findByRole("alertdialog")).getByRole("button", {
			name: "Abort rebase",
		}),
	);
	rerender(<RepositoryOperationBanner {...props} repositoryId="two" />);
	await act(async () => pending.resolve({}));
	expect(toast.dismiss).toHaveBeenCalledWith("busy");
	expect(props.onRefresh).not.toHaveBeenCalled();
	expect(screen.queryByRole("alertdialog")).toBeNull();
	expect(toast.success).not.toHaveBeenCalled();
	expect(
		send.mock.calls.filter(
			([c]) => c.commandType === "AbortRepositoryOperation",
		),
	).toHaveLength(1);
});
