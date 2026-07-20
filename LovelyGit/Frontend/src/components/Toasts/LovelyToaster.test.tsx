// @vitest-environment jsdom

import { act, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import { resetToastsForTests, toast } from "@/lib/toast";
import { LovelyToaster } from "./LovelyToaster";

describe("LovelyToaster", () => {
	beforeEach(resetToastsForTests);
	afterEach(resetToastsForTests);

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
});
