// @vitest-environment jsdom
import { act, fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, expect, it, vi } from "vitest";
import type {
	RepositoryRefsResponse,
	RepositoryWorktreeItem,
} from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { resetToastsForTests } from "@/lib/toast";
import { deferred } from "@/test/remoteSync";
import { useWorktreeMutations } from "../hooks/useWorktreeMutations";
import { CreateWorktreeDialog } from "./CreateWorktreeDialog";
import { WorktreeManagementDialogs } from "./WorktreeManagementDialogs";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/repositoryContext", () => ({
	useRepositoryContext: () => ({ repositories: [] }),
}));
const send = vi.mocked(sendRequestWithResponse);
const linked: RepositoryWorktreeItem = {
	path: "C:/review",
	branchName: "review",
	detachedHead: null,
	isLocked: false,
	isCurrent: false,
	isMain: false,
	lockReason: "",
};
afterEach(() => {
	resetToastsForTests();
	send.mockReset();
});

function Controls({ refs = null }: { refs?: RepositoryRefsResponse | null }) {
	const controller = useWorktreeMutations({
		repositoryId: "source",
		onRepositoryChanged: vi.fn(),
		onWorktreeLockChanged: vi.fn(),
		onWorktreeRemoved: vi.fn(),
	});
	return (
		<>
			<button
				type="button"
				onClick={() => controller.setCreateBranchName("review")}
			>
				Create
			</button>
			<button type="button" onClick={() => controller.manage("Lock", linked)}>
				Lock
			</button>
			<WorktreeManagementDialogs
				controller={controller}
				repositoryRefs={refs}
			/>
		</>
	);
}

it("does not scan all refs while the picker is closed or a branch is preselected", async () => {
	let reads = 0;
	const ref = {
		get kind() {
			reads++;
			return "Local";
		},
		name: "review",
	};
	const refs = {
		refs: Array(50000).fill(ref),
		worktrees: [],
	} as unknown as RepositoryRefsResponse;
	const user = userEvent.setup();
	render(<Controls refs={refs} />);
	await user.click(screen.getByText("Create"));
	await screen.findByRole("textbox");
	expect(reads).toBe(0);
});

it.each([
	[
		"Create",
		"Create worktree",
		"C:/review",
		"The destination is already saved",
	],
	[
		"Lock",
		"Lock worktree",
		"Portable drive",
		"Reconnect the original checkout",
	],
])("keeps %s input, announces the failure and permits a keyboard retry", async (open, submit, value, failure) => {
	const user = userEvent.setup();
	send.mockRejectedValueOnce(new Error(failure)).mockResolvedValueOnce(null);
	render(<Controls />);
	await user.click(screen.getByText(open));
	const input = await screen.findByRole("textbox");
	await user.type(input, value);
	await user.keyboard("{Enter}");
	expect(await screen.findByRole("alert")).toHaveTextContent(failure);
	expect(input).toHaveValue(value);
	expect(input).toHaveFocus();
	expect(screen.getByRole("button", { name: submit })).toBeEnabled();
	await user.keyboard("{Enter}");
	expect(send).toHaveBeenCalledTimes(2);
	expect(screen.queryByRole("dialog")).toBeNull();
});

it("keeps manual input through a picker failure and cancellation, then accepts a new folder", async () => {
	const user = userEvent.setup();
	const picker = deferred<string | null>();
	const choose = vi
		.fn()
		.mockReturnValueOnce(picker.promise)
		.mockResolvedValueOnce(null)
		.mockResolvedValueOnce("C:/empty");
	const create = vi.fn();
	render(
		<CreateWorktreeDialog
			branchName="review"
			branches={[]}
			existingWorktree={null}
			isBusy={false}
			onBranchChange={vi.fn()}
			onChooseDestination={choose}
			onClose={vi.fn()}
			onCreate={create}
			onOpenExisting={vi.fn()}
		/>,
	);
	const input = screen.getByRole("textbox");
	const browse = screen.getByRole("button", { name: /browse/i });
	const submit = screen.getByRole("button", { name: "Create worktree" });
	await user.type(input, "C:/manual");
	await user.click(browse);
	expect(submit).toBeDisabled();
	const form = input.closest("form");
	if (!form) throw new Error("Expected a worktree form");
	fireEvent.submit(form);
	expect(create).not.toHaveBeenCalled();
	await act(async () => picker.reject(new Error("Picker unavailable")));
	expect(await screen.findByRole("alert")).toHaveTextContent(
		"Picker unavailable",
	);
	expect(input).toHaveFocus();
	await user.click(browse);
	expect(screen.queryByRole("alert")).toBeNull();
	expect(input).toHaveValue("C:/manual");
	await user.click(browse);
	expect(input).toHaveValue("C:/empty");
	await user.click(submit);
	expect(create).toHaveBeenCalledExactlyOnceWith("C:/empty");
});

it("blocks dismissal and duplicate submission until a lock finishes", async () => {
	const user = userEvent.setup();
	const pending = deferred<null>();
	send.mockReturnValueOnce(pending.promise);
	render(<Controls />);
	await user.click(screen.getByText("Lock"));
	const input = await screen.findByRole("textbox");
	await user.type(input, "Away{Enter}");
	expect(input).toBeDisabled();
	expect(screen.queryByRole("button", { name: "Close" })).toBeNull();
	expect(screen.getByRole("button", { name: "Cancel" })).toBeDisabled();
	await user.keyboard("{Escape}");
	const form = input.closest("form");
	if (!form) throw new Error("Expected a worktree form");
	fireEvent.submit(form);
	expect(screen.getByRole("dialog")).toBeVisible();
	expect(send).toHaveBeenCalledOnce();
	await act(async () => pending.resolve(null));
	expect(screen.queryByRole("dialog")).toBeNull();
});

it.each([
	"Create",
	"Lock",
])("handles WebView Enter in %s without a generated click", async (open) => {
	const user = userEvent.setup();
	send.mockResolvedValueOnce(null);
	render(<Controls />);
	await user.click(screen.getByText(open));
	const input = await screen.findByRole("textbox");
	await user.type(input, open === "Create" ? "C:/empty" : "Away");
	fireEvent.keyDown(input, { key: "Enter", isComposing: true });
	fireEvent.keyDown(input, { key: "Enter", repeat: true });
	expect(send).not.toHaveBeenCalled();
	await act(async () => {
		fireEvent.keyDown(input, { key: "Enter" });
	});
	expect(send).toHaveBeenCalledOnce();
	expect(screen.queryByRole("dialog")).toBeNull();
});
