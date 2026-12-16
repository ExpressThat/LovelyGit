// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import type { CommitDetailsResponse } from "@/generated/types";
import { CommitDetails } from "./CommitDetails";

const useCommitDetails = vi.hoisted(() => vi.fn());

vi.mock("./useCommitDetails", () => ({ useCommitDetails }));
vi.mock("./useCommitDetailsRefs", () => ({
	useCommitDetailsRefs: () => [],
}));

describe("CommitDetails metadata", () => {
	it("exposes hidden controls while preserving ordinary Unicode", () => {
		const unsafe = details();
		unsafe.subject = "Publish invoice-\u202etxt.exe";
		unsafe.author = "Build \u202eresU";
		unsafe.email = "zero\u200bwidth@example.test";
		load(unsafe);

		renderDetails();

		expect(
			screen.getByRole("heading", {
				name: "Publish invoice-[right-to-left override, U+202E]txt.exe",
			}),
		).toHaveTextContent("Publish invoice-[U+202E]txt.exe");
		expect(
			screen.getByRole("group", {
				name: "Author: Build [right-to-left override, U+202E]resU, email: zero[zero width space, U+200B]width@example.test",
			}),
		).toHaveTextContent("Build [U+202E]resU <zero[U+200B]width@example.test>");
	});

	it("does not repeat a subject-only message below the metadata", () => {
		load(details());

		renderDetails();

		expect(
			screen.queryByRole("region", { name: "Commit message" }),
		).not.toBeInTheDocument();
		expect(
			screen.queryByRole("button", { name: "Show full metadata" }),
		).not.toBeInTheDocument();
		expect(
			screen.getByRole("group", { name: "Commit copy actions" }),
		).toHaveAttribute("role", "group");
		expect(
			screen.getByRole("region", { name: "Changed files" }),
		).toHaveAttribute("role", "region");
	});

	it("names a commit whose subject is only whitespace", () => {
		const noSubject = details();
		noSubject.subject = "   ";
		noSubject.body = "   \n\nMeaningful body survives";
		noSubject.message = noSubject.body;
		load(noSubject);

		renderDetails();

		expect(
			screen.getByRole("heading", { name: "(no commit subject)" }),
		).toBeInTheDocument();
		expect(
			screen.getByRole("region", { name: "Commit message" }),
		).toHaveTextContent("Meaningful body survives");
		expect(screen.queryByRole("button", { name: "Copy subject" })).toBeNull();
		expect(
			screen.getByRole("button", { name: "Copy message" }),
		).toBeInTheDocument();
	});

	it("distinguishes a completely empty commit message", () => {
		const emptyMessage = details();
		emptyMessage.subject = "";
		emptyMessage.body = "";
		emptyMessage.message = "";
		load(emptyMessage);

		renderDetails();

		expect(
			screen.getByRole("heading", { name: "(no commit message)" }),
		).toBeInTheDocument();
		expect(screen.queryByRole("region", { name: "Commit message" })).toBeNull();
		expect(screen.queryByRole("button", { name: "Copy subject" })).toBeNull();
		expect(screen.queryByRole("button", { name: "Copy message" })).toBeNull();
	});

	it("keeps extreme metadata compact until the user expands it", async () => {
		const user = userEvent.setup();
		const longDetails = details();
		longDetails.subject = `Subject-${"unbroken".repeat(30)}`;
		longDetails.author = `Author-${"long".repeat(35)}`;
		longDetails.email = `${"address".repeat(20)}@example.test`;
		longDetails.body = "The useful commit body";
		longDetails.message = `${longDetails.subject}\n\n${longDetails.body}`;
		load(longDetails);

		renderDetails();

		const heading = screen.getByRole("heading", { name: longDetails.subject });
		const identity = screen.getByRole("group", { name: /^Author:/ });
		const disclosure = screen.getByRole("button", {
			name: "Show full metadata",
		});
		expect(heading).toHaveClass("line-clamp-3");
		expect(identity).toHaveClass("line-clamp-2");
		expect(disclosure).toHaveAttribute("aria-expanded", "false");
		expect(disclosure.getAttribute("aria-controls")?.split(" ")).toEqual([
			heading.id,
			identity.id,
		]);
		expect(
			screen.getByRole("region", { name: "Commit message" }),
		).toHaveTextContent(longDetails.body);
		expect(
			screen.getByRole("region", { name: "Commit message" }),
		).not.toHaveTextContent(longDetails.subject);

		await user.click(disclosure);
		expect(heading).not.toHaveClass("line-clamp-3");
		expect(identity).not.toHaveClass("line-clamp-2");
		expect(
			screen.getByRole("button", { name: "Collapse metadata" }),
		).toHaveAttribute("aria-expanded", "true");
	});
});

function load(value: CommitDetailsResponse) {
	useCommitDetails.mockReturnValue({
		retry: vi.fn(),
		state: {
			details: value,
			comparisonParentIndex: 0,
			isRefreshing: false,
			refreshError: null,
			status: "loaded",
		},
	});
}

function renderDetails() {
	return render(
		<CommitDetails
			commitHash={"a".repeat(40)}
			onOpenFileBlame={vi.fn()}
			onOpenFileHistory={vi.fn()}
			onParentIndexChange={vi.fn()}
			onSelectFile={vi.fn()}
			parentIndex={0}
			repositoryId="repo"
		/>,
	);
}

function details(): CommitDetailsResponse {
	return {
		author: "Ada",
		body: "",
		changedFiles: [],
		date: 1,
		email: "ada@example.test",
		hash: "a".repeat(40),
		hasLineStats: true,
		hasUnavailableObjects: false,
		message: "Recovered commit",
		parents: [],
		signatureKind: "None",
		stats: { additions: 0, deletions: 0 },
		subject: "Recovered commit",
	};
}
