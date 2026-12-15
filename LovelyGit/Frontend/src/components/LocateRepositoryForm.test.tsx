// @vitest-environment jsdom
import {
	act,
	fireEvent,
	render,
	screen,
	waitFor,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, expect, it, vi } from "vitest";
import { nativeDialogTimeoutMs } from "@/lib/nativeDialogTimeout";
import { LocateRepositoryForm } from "./LocateRepositoryForm";

const mocks = vi.hoisted(() => ({
	send: vi.fn(),
	update: vi.fn(),
	done: vi.fn(),
	cancel: vi.fn(),
}));
vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: mocks.send }));
vi.mock("@/lib/repositoryContext", () => ({
	useRepositoryContext: () => ({ reconcileMovedRepository: mocks.update }),
}));
const restored = { id: "saved", name: "Harbor", path: "Z:/Moved/Harbor" };
const previousPath = "Z:/Old/Harbor";

function setup(checking = false) {
	const user = userEvent.setup();
	const view = render(
		<LocateRepositoryForm
			checking={checking}
			previousPath={previousPath}
			repositoryId="saved"
			onCancel={mocks.cancel}
			onReconnected={mocks.done}
		/>,
	);
	const field = screen.getByRole("textbox", { name: "New repository folder" });
	const browse = screen.getByRole("button", { name: "Browse" });
	const save = screen.getByRole("button", { name: "Reconnect" });
	return { user, field, browse, save, view };
}

beforeEach(() => vi.resetAllMocks());

it("starts focused and prevents blank and unchanged paths, including Enter", async () => {
	const { field, save, user } = setup();
	expect(field).toHaveFocus();
	expect(save).toBeDisabled();
	await user.type(field, "   {Enter}");
	expect(save).toBeDisabled();
	await user.type(field, `${previousPath} {Enter}`);
	expect(save).toBeDisabled();
	expect(screen.getByRole("status")).toHaveTextContent("saved path");
	await user.keyboard("{Escape}");
	expect(mocks.cancel).toHaveBeenCalledTimes(1);
	expect(mocks.send).not.toHaveBeenCalled();
	expect(mocks.update).not.toHaveBeenCalled();
});

it("keeps submission disabled during a concurrent check", async () => {
	const { field, save, user } = setup(true);
	await user.type(field, `${restored.path}{Enter}`);
	expect(save).toBeDisabled();
	expect(mocks.send).not.toHaveBeenCalled();
});

it("keeps the typed path after picker cancellation, restores focus and waits for explicit confirmation", async () => {
	const { field, browse, save, user } = setup();
	mocks.send
		.mockResolvedValueOnce(null)
		.mockResolvedValueOnce({ parentPath: restored.path });
	await user.type(field, "Z:/Typed");
	await user.click(browse);
	expect(field).toHaveValue("Z:/Typed");
	expect(field).toHaveFocus();
	expect(mocks.send).toHaveBeenCalledWith(
		{ commandType: "ChooseMovedRepository" },
		{ timeoutMs: nativeDialogTimeoutMs },
	);
	await user.click(browse);
	expect(field).toHaveValue(restored.path);
	expect(field).toHaveFocus();
	expect(save).toBeEnabled();
	expect(mocks.send).toHaveBeenCalledTimes(2);
	expect(mocks.update).not.toHaveBeenCalled();
	expect(mocks.done).not.toHaveBeenCalled();
});

it("supports manual input and retry after picker or command errors", async () => {
	const { field, browse, save, user } = setup();
	mocks.send
		.mockRejectedValueOnce(new Error("Picker unavailable"))
		.mockRejectedValueOnce(new Error("Folder already open"))
		.mockResolvedValueOnce(restored);
	await user.click(browse);
	expect(await screen.findByRole("alert")).toHaveTextContent(
		"Picker unavailable",
	);
	expect(field).toHaveFocus();
	fireEvent.input(field, { target: { value: `  ${restored.path} ` } });
	expect(screen.queryByRole("alert")).toBeNull();
	await user.click(save);
	expect(await screen.findByRole("alert")).toHaveTextContent(
		"Folder already open",
	);
	expect(field).toHaveValue(`  ${restored.path} `);
	expect(field).toHaveAccessibleDescription(/Folder already open/);
	expect(field).toHaveFocus();
	expect(save).toBeEnabled();
	expect(mocks.update).not.toHaveBeenCalled();
	expect(mocks.done).not.toHaveBeenCalled();
	await user.keyboard("{Enter}");
	await waitFor(() => expect(mocks.done).toHaveBeenCalledTimes(1));
	expect(mocks.send).toHaveBeenLastCalledWith({
		commandType: "ReconnectRepository",
		arguments: {
			expectedPath: previousPath,
			newPath: restored.path,
			knownRepositoryId: "saved",
		},
	});
	expect(mocks.update).toHaveBeenCalledExactlyOnceWith(restored, previousPath);
});

it.each([
	null,
	{ ...restored, id: "other" },
	{ ...restored, path: null },
])("rejects an unconfirmed update %#", async (response) => {
	const { field, save, user } = setup();
	mocks.send.mockResolvedValueOnce(response);
	await user.type(field, restored.path);
	await user.click(save);
	expect(await screen.findByRole("alert")).toHaveTextContent(
		"could not confirm",
	);
	expect(save).toBeEnabled();
	expect(mocks.update).not.toHaveBeenCalled();
	expect(mocks.done).not.toHaveBeenCalled();
});

it("coalesces duplicate submissions and never retries another tab after leaving", async () => {
	const { field, save, user, view } = setup();
	let complete!: (value: typeof restored) => void;
	const pending = new Promise<typeof restored>((resolve) => {
		complete = resolve;
	});
	mocks.send.mockReturnValueOnce(pending);
	await user.type(field, restored.path);
	await user.click(save);
	const form = screen.getByRole("form", { name: "Locate repository" });
	fireEvent.submit(form);
	fireEvent.keyDown(form, { key: "Escape" });
	expect(mocks.send).toHaveBeenCalledTimes(1);
	expect(mocks.cancel).not.toHaveBeenCalled();
	expect(screen.getByRole("status")).toHaveTextContent("Reconnecting");
	expect(screen.getByRole("button", { name: "Cancel" })).toBeDisabled();
	expect(field).toBeDisabled();
	view.unmount();
	await act(async () => complete(restored));
	expect(mocks.update).toHaveBeenCalledExactlyOnceWith(restored, previousPath);
	expect(mocks.done).not.toHaveBeenCalled();
});
