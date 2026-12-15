import { afterEach, expect, it } from "vitest";
import {
	commitDraftSubmission,
	editCommitDraft,
	forgetCommitDraft,
	getCommitDraft,
	hasCommitDraft,
} from "./commitDrafts";

const id = "reviewed-target";
const main = "refs/heads/main";
const other = "refs/heads/other";

afterEach(() => forgetCommitDraft(id));

it("clears only the amended branch and preserves an ordinary message", () => {
	const hash = "a".repeat(40);
	editCommitDraft(id, { title: "Later", body: "" });
	editCommitDraft(id, { title: "Main", body: "" }, hash, main);
	editCommitDraft(id, { title: "Other", body: "" }, hash, other);

	const submit = commitDraftSubmission(id, main);
	submit.setIsCommitting(true);
	submit.onCommitted();
	submit.setIsCommitting(false);

	const current = getCommitDraft(id);
	expect(current.normal.title).toBe("Later");
	expect(current.amend?.has(main)).toBe(false);
	expect(current.amend?.get(other)?.title).toBe("Other");
	expect(hasCommitDraft(current)).toBe(true);
});

it("preserves a rejected amendment until a reviewed retry succeeds", () => {
	editCommitDraft(id, { title: "Draft", body: "" }, "a".repeat(40), main);
	const first = commitDraftSubmission(id, main);
	first.setIsCommitting(true);
	first.onError("The branch changed.");
	first.setIsCommitting(false);
	expect(getCommitDraft(id).error).toBe("The branch changed.");
	expect(getCommitDraft(id).amend?.get(main)?.title).toBe("Draft");
	const retry = commitDraftSubmission(id, main);
	retry.setIsCommitting(true);
	retry.onCommitted();
	retry.setIsCommitting(false);
	expect(hasCommitDraft(getCommitDraft(id))).toBe(false);
	expect(getCommitDraft(id).error).toBeNull();
});
