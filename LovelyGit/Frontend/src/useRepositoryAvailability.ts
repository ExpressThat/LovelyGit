import { useEffect, useRef, useState } from "react";
import { invalidateCommitGraphSession } from "@/components/CommitGraph/hooks/commitGraphSession";
import { invalidateCachedWorkingTreeChanges } from "@/components/WorkingChanges/workingTreeChangesCache";
import { invalidateWorkingTreeSummary } from "@/components/WorkingChanges/workingTreeSummaryCache";
import { sendRequestWithResponse } from "@/lib/commands";
import { subscribeToRepositoryFailures } from "@/lib/repositoryCommandFailures";

type Access = {
	id: string;
	error: string | null;
	checking: boolean;
};

export function useRepositoryAvailability(repositoryId: string | null) {
	const [access, setAccess] = useState<Access | null>(null);
	const retry = useRef<(() => void) | null>(null);

	useEffect(() => {
		setAccess(null);
		if (!repositoryId) return;
		let active = true;
		let pending = false;
		let ready = false;

		const check = async () => {
			if (pending || !active) return;
			pending = true;
			if (!ready) {
				setAccess((current) => current && { ...current, checking: true });
			}
			try {
				await sendRequestWithResponse({
					commandType: "CheckRepositoryAvailability",
					arguments: { knownRepositoryId: repositoryId },
				});
				if (!active || ready) return;
				ready = true;
				setAccess({ id: repositoryId, error: null, checking: false });
			} catch (error) {
				if (!active) return;
				ready = false;
				invalidateCommitGraphSession(repositoryId);
				invalidateCachedWorkingTreeChanges(repositoryId);
				invalidateWorkingTreeSummary(repositoryId);
				setAccess({
					id: repositoryId,
					error:
						error instanceof Error && error.message
							? error.message
							: "LovelyGit couldn’t check this repository.",
					checking: false,
				});
			} finally {
				pending = false;
			}
		};

		retry.current = check;
		void check();
		window.addEventListener("focus", check);
		const unsubscribe = subscribeToRepositoryFailures((id) => {
			if (id === repositoryId && ready) void check();
		});
		return () => {
			active = false;
			retry.current = null;
			window.removeEventListener("focus", check);
			unsubscribe();
		};
	}, [repositoryId]);

	const current = access?.id === repositoryId ? access : null;
	return {
		readyId: current && !current.error ? current.id : null,
		error: current?.error ?? null,
		checking: current?.checking ?? Boolean(repositoryId),
		retry: () => retry.current?.(),
	};
}
