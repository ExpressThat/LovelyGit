import { editCommitDraft, forgetCommitDraft } from "@/lib/commitDrafts";
import { sampleRepository } from "../../.storybook/fixtureBridge";

export function unsentDraft(id = sampleRepository.id) {
	editCommitDraft(id, { title: "Check tide marks", body: "" });
	return () => forgetCommitDraft(id);
}
