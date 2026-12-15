// @vitest-environment jsdom

import {
	act,
	fireEvent,
	render,
	screen,
	waitFor,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { getToastSnapshot, resetToastsForTests, toast } from "@/lib/toast";
import { LovelyToaster } from "./LovelyToaster";

describe("LovelyToaster", () => {
	beforeEach(resetToastsForTests);
	afterEach(() => {
		resetToastsForTests();
		vi.useRealTimers();
	});

	it("pauses the remaining time for pointer and focus independently, even when a result replaces loading", () => {
		vi.useFakeTimers();
		render(<LovelyToaster />);
		act(() => {
			toast.loading("Staging", { id: "stage" });
		});
		const notice = screen.getByRole("status");
		const button = screen.getByRole("button");
		fireEvent.pointerEnter(notice);
		act(() => {
			toast.success("Staged", { id: "stage", duration: 3000 });
			vi.advanceTimersByTime(5000);
		});
		expect(notice).toHaveTextContent("Staged");
		expect(getToastSnapshot()).toHaveLength(1);
		act(() => button.focus());
		fireEvent.pointerLeave(notice);
		act(() => vi.advanceTimersByTime(6000));
		expect(getToastSnapshot()).toHaveLength(1);
		act(() => {
			button.blur();
			vi.advanceTimersByTime(2000);
		});
		fireEvent.pointerEnter(notice);
		act(() => vi.advanceTimersByTime(5000));
		fireEvent.pointerLeave(notice);
		act(() => vi.advanceTimersByTime(999));
		expect(getToastSnapshot()).toHaveLength(1);
		act(() => vi.advanceTimersByTime(1));
		expect(getToastSnapshot()).toHaveLength(0);
	});

	it("presents semantic errors with details and an accessible dismissal", async () => {
		const user = userEvent.setup();
		render(<LovelyToaster />);
		act(() => {
			toast.error("Push failed", {
				description: "The remote rejected the update.",
				duration: 0,
			});
		});

		expect(screen.getByRole("alert")).toHaveTextContent("Push failed");
		expect(screen.getByRole("alert")).toHaveTextContent(
			"The remote rejected the update.",
		);
		await user.click(
			screen.getByRole("button", { name: "Dismiss notification" }),
		);
		await waitFor(() =>
			expect(screen.queryByRole("alert")).not.toBeInTheDocument(),
		);
	});

	it("replaces a loading notification without duplicating its live region", () => {
		render(<LovelyToaster />);
		let id: string | number = "";
		act(() => {
			id = toast.loading("Checking out branch");
		});
		expect(screen.getAllByRole("status")).toHaveLength(1);

		act(() => {
			toast.success("Branch checked out", { duration: 0, id });
		});
		expect(screen.getAllByRole("status")).toHaveLength(1);
		expect(screen.getByRole("status")).toHaveTextContent("Branch checked out");
		expect(screen.queryByText("Checking out branch")).not.toBeInTheDocument();
	});
	it("resumes expiry after a hovered stack is emptied or unmounted", () => {
		vi.useFakeTimers();
		const { unmount } = render(<LovelyToaster />);
		const first = "save";
		act(() => {
			toast.loading("Saving", { id: first });
		});
		act(() => {
			toast.success("Saved", { id: first });
		});
		fireEvent.pointerEnter(screen.getByRole("status"));
		act(() => toast.dismiss(first));
		act(() => {
			toast.info("Temporary");
			vi.advanceTimersByTime(4010);
		});
		expect(getToastSnapshot()).toHaveLength(0);
		act(() => {
			toast.info("New notice");
		});
		fireEvent.pointerEnter(screen.getByText("New notice"));
		vi.advanceTimersByTime(5000);
		expect(getToastSnapshot()).toHaveLength(1);
		unmount();
		vi.advanceTimersByTime(4010);
		expect(getToastSnapshot()).toEqual([]);
	});
	it("supports mouse-only hover events and resumes after leaving", () => {
		vi.useFakeTimers();
		render(<LovelyToaster />);
		act(() => {
			toast.success("Staged all changes");
		});
		const close = screen.getByRole("button");
		fireEvent.mouseOver(close);
		act(() => vi.advanceTimersByTime(4400));
		expect(getToastSnapshot()).toHaveLength(1);
		fireEvent.mouseOut(close);
		act(() => vi.advanceTimersByTime(4000));
		expect(getToastSnapshot()).toHaveLength(0);
	});
});
