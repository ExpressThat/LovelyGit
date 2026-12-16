import { useCallback, useLayoutEffect, useMemo, useRef, useState } from "react";
import type { GitSubmodule, SubmoduleAction } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitMutationTimeoutMs } from "@/lib/gitMutationTimeout";
import { toast } from "@/lib/toast";

export function useSubmoduleManager(repositoryId: string | null) {
	const [submodules, setSubmodules] = useState<GitSubmodule[]>([]);
	const [isLoading, setIsLoading] = useState(false);
	const [busy, setBusy] = useState<{
		path: string;
		action: SubmoduleAction;
	} | null>(null);
	const [error, setError] = useState<string | null>(null);
	const [failure, setFailure] = useState<string | null>(null);
	const visit = useMemo(() => ({ repositoryId }), [repositoryId]);
	const active = useRef<typeof visit | null>(null);
	const pending = useRef(false);
	const rows = useRef<GitSubmodule[] | null>(null);

	useLayoutEffect(() => {
		active.current = visit;
		pending.current = false;
		rows.current = null;
		setSubmodules([]);
		setIsLoading(false);
		setBusy(null);
		setError(null);
		setFailure(null);
		return () => {
			active.current = null;
		};
	}, [visit]);

	const refresh = useCallback(
		async (completed?: string) => {
			if (!visit.repositoryId || active.current !== visit) return;
			setError(null);
			setFailure(null);
			rows.current = null;
			try {
				const response = await sendRequestWithResponse({
					commandType: "GetSubmodules",
					arguments: { repositoryId: visit.repositoryId },
				});
				if (active.current !== visit) return;
				if (!Array.isArray(response))
					throw new Error("Could not verify the submodule list.");
				rows.current = response;
				setSubmodules(response);
				if (completed) toast.success(completed);
			} catch (loadError) {
				if (active.current !== visit) return;
				setSubmodules([]);
				const detail = message(loadError, "Could not read submodules");
				setError(
					completed
						? `${completed}. The list could not refresh. ${detail} Refresh before taking another action.`
						: detail,
				);
			}
		},
		[visit],
	);

	const load = useCallback(async () => {
		if (!visit.repositoryId || active.current !== visit || pending.current)
			return;
		pending.current = true;
		setIsLoading(true);
		try {
			await refresh();
		} finally {
			if (active.current === visit) {
				pending.current = false;
				setIsLoading(false);
			}
		}
	}, [visit, refresh]);

	async function run(
		path: string,
		action: SubmoduleAction,
		reviewed?: string | null,
	) {
		if (!repositoryId || active.current !== visit || pending.current || error)
			return false;
		const selected = rows.current?.find((row) => row.path === path);
		if (!selected) return false;
		const expectedReviewId =
			action === "Deinitialize" ? (selected?.reviewId ?? null) : null;
		if (
			action === "Deinitialize" &&
			(!expectedReviewId ||
				selected?.state !== "Current" ||
				reviewed !== expectedReviewId)
		) {
			setFailure("Refresh the list and review the selected checkout again.");
			return false;
		}
		pending.current = true;
		setFailure(null);
		setBusy({ path, action });
		try {
			await sendRequestWithResponse(
				{
					commandType: "ManageSubmodule",
					arguments: { action, path, repositoryId, expectedReviewId },
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
			if (active.current !== visit) return false;
			await refresh(successMessage(action));
			return active.current === visit;
		} catch (runError) {
			if (active.current !== visit) return false;
			const detail = message(runError, "Git could not update this submodule");
			const timeout = detail.includes("Timed out");
			if (timeout || /refresh|before retrying|may have changed/i.test(detail)) {
				rows.current = null;
				setSubmodules([]);
				setError(
					timeout
						? "Git may still be running. Check the submodule folder and refresh before trying again."
						: detail,
				);
				return true;
			}
			setFailure(detail);
			if (action !== "Deinitialize") toast.error(detail, { duration: 8_000 });
			return false;
		} finally {
			if (active.current === visit) {
				pending.current = false;
				setBusy(null);
			}
		}
	}

	return {
		busyPath: busy?.path ?? null,
		busyAction: busy?.action ?? null,
		error,
		failure,
		clearFailure: () => setFailure(null),
		isLoading,
		load,
		run,
		submodules,
	};
}

function successMessage(action: SubmoduleAction) {
	if (action === "Initialize") return "Submodule initialized";
	if (action === "Update") return "Submodule updated";
	if (action === "Synchronize") return "Submodule URLs synchronized";
	return "Submodule deinitialized";
}

function message(error: unknown, fallback: string) {
	return error instanceof Error && error.message ? error.message : fallback;
}
