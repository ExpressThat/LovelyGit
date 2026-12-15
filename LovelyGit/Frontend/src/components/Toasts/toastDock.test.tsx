// @vitest-environment jsdom

import { act, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { SlidingDetailsPanel } from "@/components/DetailsPanel/SlidingDetailsPanel";
import { resetToastsForTests, toast } from "@/lib/toast";
import { LovelyToaster } from "./LovelyToaster";

vi.mock("@/lib/settings/settingsStore", () => ({
	setSetting: vi.fn(),
	useSetting: () => 440,
}));

function view(open: boolean, covered = false, key = "workingChanges") {
	return (
		<>
			<button type="button">Start</button>
			<SlidingDetailsPanel
				contentKey={key}
				isOpen={open}
				isCoveredOnCompact={covered}
				onClose={vi.fn()}
				title="Working Changes"
			>
				<button type="button">Commit</button>
			</SlidingDetailsPanel>
			<LovelyToaster />
		</>
	);
}

beforeEach(resetToastsForTests);
afterEach(() => {
	resetToastsForTests();
	vi.restoreAllMocks();
});

it("moves a live notification into Working Changes and back without duplicating or resetting it", async () => {
	const { rerender } = render(view(false));
	const id = "create";
	act(() => {
		toast.loading("Creating checkout", { id });
	});
	await screen.findByText("Creating checkout");
	rerender(view(true));
	const panel = screen.getByRole("complementary");
	expect(within(panel).getByRole("status")).toHaveTextContent(
		"Creating checkout",
	);
	expect(screen.getAllByRole("region", { name: "Notifications" })).toHaveLength(
		1,
	);
	const commit = screen.getByRole("button", { name: "Commit" });
	commit.focus();
	act(() => {
		toast.error("Cannot stage", { id, duration: 0 });
	});
	expect(commit).toHaveFocus();
	expect(within(panel).getByRole("alert")).toHaveTextContent("Cannot stage");
	expect(screen.queryByRole("status")).toBeNull();
	rerender(view(true, false, "commit:abc"));
	expect(within(panel).queryByRole("alert")).toBeNull();
	expect(screen.getAllByRole("alert")).toHaveLength(1);
	rerender(view(true));
	expect(within(panel).getByRole("alert")).toHaveTextContent("Cannot stage");
	rerender(view(false));
	await waitFor(() => expect(screen.queryByRole("complementary")).toBeNull());
	expect(screen.getByRole("alert")).toHaveTextContent("Cannot stage");
});

it.each([
	false,
	true,
])("keeps notifications visible across compact and wide diffs (emulated media %s)", (emulated) => {
	const add = vi.spyOn(window, "addEventListener");
	const remove = vi.spyOn(window, "removeEventListener");
	let compact = true;
	vi.spyOn(window, "matchMedia").mockImplementation(
		(media) =>
			({
				media,
				get matches() {
					return compact;
				},
				addEventListener: () => {
					if (emulated) throw new TypeError("Illegal invocation");
				},
				removeEventListener: () => {
					if (emulated) throw new TypeError("Illegal invocation");
				},
			}) as unknown as MediaQueryList,
	);
	const { unmount } = render(view(true, true));
	act(() => {
		toast.warning("Conflicting edits", { duration: 0 });
	});
	const panel = screen.getByRole("complementary");
	const warning = () => screen.getByRole("status");
	expect(panel).not.toContainElement(warning());
	act(() => {
		compact = false;
		window.dispatchEvent(new Event("resize"));
	});
	expect(panel).toContainElement(warning());
	act(() => {
		compact = true;
		window.dispatchEvent(new Event("resize"));
	});
	expect(panel).not.toContainElement(warning());
	unmount();
	const resizeListeners = add.mock.calls.filter(
		([event]) => event === "resize",
	);
	expect(resizeListeners.length).toBeGreaterThan(0);
	for (const [, listener] of resizeListeners)
		expect(remove).toHaveBeenCalledWith("resize", listener);
});

it("identifies each dismissal and returns focus without bubbling Escape to the panel", async () => {
	const user = userEvent.setup();
	const onClose = vi.fn();
	render(
		<>
			<SlidingDetailsPanel
				title="Working Changes"
				contentKey="workingChanges"
				isOpen
				onClose={onClose}
			>
				<button type="button">Commit</button>
			</SlidingDetailsPanel>
			<LovelyToaster />
		</>,
	);
	act(() => {
		toast.info("First", { duration: 0 });
		toast.error("Second", { duration: 0 });
	});
	const commit = screen.getByRole("button", { name: "Commit" });
	commit.focus();
	const dismiss = screen.getAllByRole("button", {
		name: "Dismiss notification",
	});
	expect(dismiss[0]).toHaveAccessibleDescription("Second");
	expect(dismiss[1]).toHaveAccessibleDescription("First");
	await user.tab({ shift: true });
	expect(dismiss[1]).toHaveFocus();
	await user.keyboard("{Escape}");
	await waitFor(() => expect(screen.queryByText("First")).toBeNull());
	expect(onClose).not.toHaveBeenCalled();
	expect(dismiss[0]).toHaveFocus();
	await user.keyboard("{Enter}");
	await waitFor(() => expect(screen.queryByText("Second")).toBeNull());
	expect(commit).toHaveFocus();
});
it("returns to the panel header if an action became unavailable while reviewing its result", async () => {
	const user = userEvent.setup();
	render(view(true));
	const action = screen.getByRole("button", {
		name: "Commit",
	}) as HTMLButtonElement;
	action.focus();
	act(() => {
		toast.success("Committed", { duration: 0 });
	});
	const button = screen.getByRole("button", { name: "Dismiss notification" });
	button.focus();
	action.disabled = true;
	await user.keyboard("{Escape}");
	await waitFor(() => expect(screen.queryByText("Committed")).toBeNull());
	expect(
		screen.getByRole("button", { name: "Close working changes" }),
	).toHaveFocus();
});
