import { useEffect, useState } from "react";
import type { TagCheckoutReview } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitTextForDisplay } from "@/lib/gitTextDisplay";

const fullId = /^(?:[a-f0-9]{40}|[a-f0-9]{64})$/i;

export function useTagCheckoutReview(
	repositoryId: string | null,
	tagName: string,
	selectedObjectHash: string,
) {
	const [attempt, setAttempt] = useState(0);
	const [result, setResult] = useState<{
		key: string;
		review: TagCheckoutReview | null;
		error: string | null;
	} | null>(null);
	const key = JSON.stringify([
		repositoryId,
		tagName,
		selectedObjectHash,
		attempt,
	]);
	const unavailable = !repositoryId
		? "Select a repository to check out this tag."
		: !tagName.trim() || !fullId.test(selectedObjectHash)
			? "Refresh the repository to review the tag and its commit."
			: null;
	useEffect(() => {
		if (!repositoryId || unavailable) return;
		let active = true;
		const load = async () => {
			try {
				const review = await sendRequestWithResponse({
					commandType: "ReviewTagCheckout",
					arguments: { repositoryId, tagName, selectedObjectHash },
				});
				if (
					!review ||
					!fullId.test(review.commitHash) ||
					typeof review.subject !== "string"
				) {
					throw new Error("Could not verify the tagged commit.");
				}
				if (active) setResult({ key, review, error: null });
			} catch (error) {
				if (active)
					setResult({
						key,
						review: null,
						error:
							error instanceof Error && error.message
								? gitTextForDisplay(error.message)
								: "Could not read this tag.",
					});
			}
		};
		void load();
		return () => {
			active = false;
		};
	}, [key, repositoryId, tagName, selectedObjectHash, unavailable]);
	const current = result?.key === key ? result : null;
	return {
		review: current?.review,
		reviewError: unavailable ?? current?.error,
		retryReview: current?.error ? () => setAttempt((value) => value + 1) : null,
	};
}
