import { useLayoutEffect, useRef, useState } from "react";
import type { WorkingTreeChangedFile } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitMutationTimeoutMs } from "@/lib/gitMutationTimeout";

export type DiscardReview = {
	files: WorkingTreeChangedFile[];
	repositoryId: string;
	review: string | null;
	error: string | null;
};

export function useDiscardReview(repositoryId: string) {
	const [pending, setPending] = useState<DiscardReview | null>(null);
	const request = useRef(0);
	const active = useRef<string | null>(null);

	useLayoutEffect(() => {
		active.current = repositoryId;
		setPending(null);
		return () => {
			active.current = null;
			request.current++;
		};
	}, [repositoryId]);

	async function select(files: WorkingTreeChangedFile[]) {
		if (active.current !== repositoryId) return;
		const id = ++request.current;
		if (!files.length) {
			setPending(null);
			return;
		}

		const selection = { files, repositoryId, review: null, error: null };
		setPending(selection);
		try {
			const result = await sendRequestWithResponse(
				{
					commandType: "ReviewWorkingTreeDiscard",
					arguments: { repositoryId, files, expectedReview: null },
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
			if (!result?.review)
				throw new Error("Could not verify the selected files.");
			if (request.current === id)
				setPending({ ...selection, review: result.review });
		} catch (error) {
			if (request.current === id)
				setPending({
					...selection,
					error:
						error instanceof Error && error.message
							? error.message
							: "Could not verify the selected files.",
				});
		}
	}

	return {
		discardReview: pending?.repositoryId === repositoryId ? pending : null,
		setDiscardFiles: select,
		isCurrentRepository: () => active.current === repositoryId,
	};
}
