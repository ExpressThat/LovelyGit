// @vitest-environment jsdom
import "./SparseCheckoutManagerContent";
import {
	act,
	render,
	renderHook,
	screen,
	waitFor,
	within,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import {
	decodeGzipBase64,
	encodeGzipBase64,
} from "@/components/CommitFileDiff/compactPayloadCompression";
import type { SparseCheckoutState } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { getToastSnapshot, resetToastsForTests } from "@/lib/toast";
import { deferred } from "@/test/remoteSync";
import { SparseCheckoutManager } from "./SparseCheckoutManager";
import { useSparseCheckoutManager } from "./useSparseCheckoutManager";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/components/CommitFileDiff/compactPayloadCompression", () => ({
	decodeGzipBase64: vi.fn(),
	encodeGzipBase64: vi.fn(),
}));

const send = vi.mocked(sendRequestWithResponse);
const sparse: SparseCheckoutState = {
	enabled: true,
	coneMode: true,
	patternText: "src",
	patternCount: 1,
	patternTextGzipBase64: "",
};
const full = { ...sparse, enabled: false, patternText: "", patternCount: 0 };
beforeEach(() => {
	vi.resetAllMocks();
});
afterEach(resetToastsForTests);

async function open() {
	const user = userEvent.setup();
	const view = render(<SparseCheckoutManager repositoryId="A" />);
	const trigger = screen.getByRole("button", {
		name: "Manage sparse checkout",
	});
	await user.click(trigger);
	return { user, view, trigger };
}

it("keeps the mode unknown while loading or offline, then recovers with a read", async () => {
	const pending = deferred<SparseCheckoutState>();
	send.mockReturnValueOnce(pending.promise).mockResolvedValueOnce(sparse);
	const { user } = await open();
	await screen.findByRole("dialog");
	expect(screen.queryByText("Full working tree active")).toBeNull();
	expect(screen.queryByRole("textbox")).toBeNull();
	await act(async () => pending.reject(new Error("Drive offline")));
	expect(await screen.findByRole("alert")).toHaveTextContent("Drive offline");
	expect(screen.queryByRole("textbox")).toBeNull();
	await user.click(screen.getByRole("button", { name: "Retry" }));
	expect(await screen.findByLabelText("Directories")).toHaveValue("src");
	expect(send.mock.calls.map(([c]) => c.commandType)).toEqual([
		"GetSparseCheckoutState",
		"GetSparseCheckoutState",
	]);
});

it("does not transfer a pending restore confirmation across repository visits", async () => {
	send.mockResolvedValue(sparse);
	const { user, view } = await open();
	await user.click(
		await screen.findByRole("button", { name: "Restore full checkout" }),
	);
	await screen.findByRole("alertdialog");
	view.rerender(<SparseCheckoutManager repositoryId="B" />);
	await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
	view.rerender(<SparseCheckoutManager repositoryId="A" />);
	expect(screen.queryByRole("alertdialog")).toBeNull();
	expect(send).toHaveBeenCalledOnce();
});

it("preserves the exact draft after a refusal and permits a corrected selection", async () => {
	send
		.mockResolvedValueOnce(full)
		.mockRejectedValueOnce(new Error("Protect ignored src/dev.local"))
		.mockResolvedValueOnce({
			...sparse,
			patternText: "docs\nsrc",
			patternCount: 2,
		});
	const { user } = await open();
	const editor = await screen.findByLabelText("Directories");
	await user.type(editor, "docs");
	const apply = screen.getByRole("button", { name: "Enable sparse checkout" });
	await user.click(apply);
	expect(await screen.findByRole("alert")).toHaveTextContent("src/dev.local");
	expect(editor).toHaveValue("docs");
	await user.type(editor, "{Enter}src");
	await user.click(apply);
	expect(await screen.findByText("Sparse working tree active")).toBeVisible();
	expect(editor).toHaveValue("docs\nsrc");
	expect(screen.queryByRole("alert")).toBeNull();
});

it("cancels a review and blocks dismissal during restore, then shows a failed result for retry", async () => {
	const pending = deferred<SparseCheckoutState>();
	send
		.mockResolvedValueOnce(sparse)
		.mockReturnValueOnce(pending.promise)
		.mockResolvedValueOnce(full);
	const { user, trigger } = await open();
	const restore = await screen.findByRole("button", {
		name: "Restore full checkout",
	});
	await user.click(restore);
	await waitFor(() =>
		expect(
			screen.getByRole("button", { name: "Keep sparse checkout" }),
		).toHaveFocus(),
	);
	await user.keyboard("{Escape}");
	await waitFor(() => expect(restore).toHaveFocus());
	expect(send).toHaveBeenCalledOnce();
	await user.click(restore);
	const review = within(await screen.findByRole("alertdialog"));
	const confirm = review.getByRole("button", { name: "Restore all files" });
	await user.click(confirm);
	expect(confirm).toBeDisabled();
	await user.keyboard("{Escape}");
	expect(screen.getByRole("alertdialog")).toBeVisible();
	await act(async () => pending.reject(new Error("Index is locked")));
	expect(await review.findByRole("alert")).toHaveTextContent("Index is locked");
	await user.click(confirm);
	await waitFor(() => expect(screen.queryByRole("alertdialog")).toBeNull());
	expect(screen.getByLabelText("Directories")).toHaveValue("");
	await waitFor(() =>
		expect(screen.getByLabelText("Directories")).toHaveFocus(),
	);
	await user.keyboard("{Escape}");
	await waitFor(() => expect(trigger).toHaveFocus());
});

it("never sends a draft that finished compressing after leaving its tab", async () => {
	const compression = deferred<string>();
	vi.mocked(encodeGzipBase64).mockReturnValue(compression.promise);
	send.mockResolvedValue(sparse);
	const { result, rerender } = renderHook(
		(id: string) => useSparseCheckoutManager(id),
		{ initialProps: "A" },
	);
	const old = result.current;
	const draft = "docs\n".repeat(15_000);
	let first!: Promise<boolean>;
	act(() => {
		first = old.run("Set", true, draft);
		void old.run("Set", true, draft);
	});
	rerender("B");
	rerender("A");
	await act(async () => {
		compression.resolve("compressed");
		await first;
		await old.run("Disable", false, "");
	});
	expect(send).not.toHaveBeenCalled();
	expect(encodeGzipBase64).toHaveBeenCalledOnce();
	expect(result.current.busyAction).toBeNull();
	expect(getToastSnapshot()).toEqual([]);
});

it("does not overwrite another tab while decoding a prior read", async () => {
	const decoder = deferred<string>();
	vi.mocked(decodeGzipBase64).mockReturnValue(decoder.promise);
	send
		.mockResolvedValueOnce({ ...sparse, patternTextGzipBase64: "packed" })
		.mockResolvedValueOnce(full);
	const { result, rerender } = renderHook(
		(id: string) => useSparseCheckoutManager(id),
		{ initialProps: "A" },
	);
	act(() => {
		void result.current.load();
	});
	await waitFor(() => expect(decodeGzipBase64).toHaveBeenCalled());
	rerender("B");
	await act(() => result.current.load());
	await act(async () => decoder.resolve("src"));
	expect(result.current.state).toEqual(full);
});

it.each([
	["Timed out waiting for a response", /still be running/i],
	["Git may have changed the original checkout", /original checkout/],
	[
		"The checkout changed. Refresh and review the changes again.",
		/checkout changed/,
	],
	["Git finished. Refresh before retrying.", /Git finished/],
	["Invalid payload", /completed/i],
] as const)("rechecks without replaying the write after %s", async (detail, expected) => {
	send.mockResolvedValueOnce(sparse);
	if (detail !== "Invalid payload")
		send.mockRejectedValueOnce(new Error(detail));
	else {
		send.mockResolvedValueOnce({ ...sparse, patternTextGzipBase64: "bad" });
		vi.mocked(decodeGzipBase64).mockRejectedValueOnce(
			new Error("Invalid payload"),
		);
	}
	send.mockResolvedValueOnce(full);
	const { result } = renderHook(() => useSparseCheckoutManager("repo"));
	await act(() => result.current.load());
	await act(() => result.current.run("Set", true, "lib"));
	expect(result.current.error).toMatch(expected);
	expect(result.current.state).toBeNull();
	await act(() => result.current.run("Set", true, "lib"));
	expect(send).toHaveBeenCalledTimes(2);
	await act(() => result.current.load());
	expect(result.current.state).toEqual(full);
	expect(send.mock.calls[2]?.[0].commandType).toBe("GetSparseCheckoutState");
});

it("retains the selection after compression fails and accepts a smaller draft", async () => {
	send.mockResolvedValueOnce(full).mockResolvedValueOnce(sparse);
	vi.mocked(encodeGzipBase64).mockRejectedValueOnce(
		new Error("Compression unavailable"),
	);
	const { result } = renderHook(() => useSparseCheckoutManager("repo"));
	await act(() => result.current.load());
	await act(() => result.current.run("Set", true, "docs\n".repeat(15000)));
	expect(result.current.failure).toBe("Compression unavailable");
	expect(result.current.state).toEqual(full);
	expect(send).toHaveBeenCalledOnce();
	await act(() => result.current.run("Set", true, "src"));
	expect(result.current.failure).toBeNull();
	expect(result.current.state).toEqual(sparse);
});
