// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import type { RepositoryRefItem } from "@/generated/types";
import { CommitDetailsRefs } from "./CommitDetailsRefs";

describe("CommitDetailsRefs", () => {
	it("shows a small reference set directly with semantic icons", () => {
		render(
			<CommitDetailsRefs
				refs={[
					ref("Local", "main"),
					ref("Remote", "origin/main"),
					ref("Tag", "v1"),
				]}
			/>,
		);

		expect(screen.getByText("3")).toBeVisible();
		expect(screen.getByTitle("main")).toBeVisible();
		expect(screen.getByTitle("origin/main")).toBeVisible();
		expect(screen.getByTitle("v1")).toBeVisible();
		expect(screen.getByTitle("main")).toHaveAccessibleName(
			"Local branch: main",
		);
		expect(screen.getByTitle("origin/main")).toHaveAccessibleName(
			"Remote branch: origin/main",
		);
		expect(screen.getByTitle("v1")).toHaveAccessibleName("Tag: v1");
		expect(
			screen.getByRole("region", { name: "Commit references" }),
		).toHaveAttribute("role", "region");
		expect(
			screen.getByRole("button", { name: "Show all 3 references" }),
		).toHaveClass("min-[1000px]:hidden");
		expect(document.querySelector("[data-commit-details-refs]")).toHaveClass(
			"min-w-0",
		);
		expect(screen.getByTitle("main")).toHaveClass("min-w-0", "max-w-full");
	});

	it("keeps ten thousand refs bounded until explicitly expanded", async () => {
		const user = userEvent.setup();
		render(<CommitDetailsRefs refs={manyRefs()} />);

		expect(screen.getAllByTitle(/perf\/ref-/)).toHaveLength(3);
		expect(screen.getByTitle("perf/ref-00000")).toHaveClass(
			"max-[999px]:max-w-[calc(100%-5.5rem)]",
		);
		expect(screen.getByTitle("perf/ref-00001")).toHaveClass(
			"max-[999px]:hidden",
		);
		const desktopExpand = screen.getByRole("button", {
			name: "Show all 10,000 references",
		});
		expect(desktopExpand).not.toHaveClass("min-[1000px]:hidden");
		await user.click(desktopExpand);
		const list = document.querySelector(
			"[data-commit-details-ref-list='virtual']",
		);
		expect(list).toBeInTheDocument();
		expect(list?.querySelector("ul")).toHaveAccessibleName("All references");
		expect(list?.querySelector("ul")).toHaveAttribute("role", "list");
		expect(list?.querySelector("li")).toHaveAttribute("role", "listitem");
		expect(list?.querySelector("li")).toHaveAttribute("aria-setsize", "10000");
		expect(list?.querySelectorAll("[title]").length).toBeLessThanOrEqual(10);
		const navigation = screen.getByRole("region", {
			name: "All references keyboard navigation",
		});
		expect(navigation).toHaveAttribute("tabindex", "0");
		expect(navigation).toHaveAttribute(
			"aria-keyshortcuts",
			"ArrowDown ArrowUp PageDown PageUp Home End",
		);
		Object.defineProperties(navigation, {
			clientHeight: { configurable: true, value: 250 },
			scrollHeight: { configurable: true, value: 10_000 },
		});
		expect(fireEvent.keyDown(navigation, { key: "ArrowDown" })).toBe(false);
		expect(navigation.scrollTop).toBe(28);
		fireEvent.keyDown(navigation, { key: "PageDown" });
		expect(navigation.scrollTop).toBe(278);
		fireEvent.keyDown(navigation, { key: "End" });
		expect(navigation.scrollTop).toBe(9_750);
		fireEvent.keyDown(navigation, { key: "Home" });
		expect(navigation.scrollTop).toBe(0);
		expect(fireEvent.keyDown(navigation, { ctrlKey: true, key: "End" })).toBe(
			true,
		);
		expect(navigation.scrollTop).toBe(0);
	});

	it("filters the virtual list and reports an empty result", async () => {
		const user = userEvent.setup();
		render(<CommitDetailsRefs refs={manyRefs()} />);
		await user.click(
			screen.getByRole("button", { name: "Show all 10,000 references" }),
		);
		const filter = screen.getByRole("textbox", {
			name: "Filter commit references",
		});

		fireEvent.input(filter, { target: { value: "ref-09999" } });
		expect(screen.getByTitle("perf/ref-09999")).toBeInTheDocument();
		fireEvent.input(filter, { target: { value: "missing" } });
		expect(
			screen.getByText("No references match this filter."),
		).toBeInTheDocument();
	});

	it("exposes invisible ref controls and filters by their displayed token", async () => {
		const user = userEvent.setup();
		const refs = [
			ref("Local", "main"),
			...Array.from({ length: 6 }, (_, index) =>
				ref("Remote", `origin/feature/ordinary-${index}`),
			),
			ref("Remote", "origin/feature/invoice-\u202etxt.exe"),
			ref("Tag", "release-\u200bhidden"),
		];
		render(<CommitDetailsRefs refs={refs} />);

		await user.click(
			screen.getByRole("button", { name: "Show all 9 references" }),
		);
		const unsafeRef = screen.getByTitle(
			"origin/feature/invoice-[U+202E]txt.exe",
		);
		expect(unsafeRef).toHaveAccessibleName(
			"Remote branch: origin/feature/invoice-[right-to-left override, U+202E]txt.exe",
		);
		expect(screen.getByTitle("release-[U+200B]hidden")).toHaveAccessibleName(
			"Tag: release-[zero width space, U+200B]hidden",
		);

		await user.type(
			screen.getByRole("textbox", { name: "Filter commit references" }),
			"U+202E",
		);
		expect(
			screen.getByTitle("origin/feature/invoice-[U+202E]txt.exe"),
		).toBeVisible();
		expect(screen.queryByTitle("release-[U+200B]hidden")).toBeNull();
	});
});

function manyRefs() {
	return Array.from({ length: 10_000 }, (_, index) =>
		ref("Local", `perf/ref-${index.toString().padStart(5, "0")}`),
	);
}

function ref(kind: RepositoryRefItem["kind"], name: string): RepositoryRefItem {
	return { commitHash: "target", kind, name, remoteUrl: null };
}
