import { useEffect, useLayoutEffect, useRef, useState } from "react";
import { StashAction } from "@/generated/types";

export type StashRecovery = {
	branch?: string;
	hash: string;
	warning: string;
};

export function useStashRecovery(
	repositoryId: string,
	open: boolean,
	loadError: string | null,
) {
	const [applied, setApplied] = useState<ReadonlySet<string>>(() => new Set());
	const [latest, setLatest] = useState<StashRecovery | null>(null);
	const reloadRef = useRef<HTMLButtonElement>(null);
	const recovery = latest?.warning === loadError ? latest : null;

	useLayoutEffect(() => {
		if (!repositoryId || !open) return;
		setApplied(new Set());
		setLatest(null);
	}, [repositoryId, open]);

	useEffect(() => {
		if (open && recovery) reloadRef.current?.focus();
	}, [open, recovery]);

	function remember(entry: StashRecovery) {
		setApplied((current) => new Set(current).add(entry.hash));
		setLatest(entry);
	}

	function alreadyApplied(action: StashAction, hash?: string) {
		return (
			(action === StashAction.Apply ||
				action === StashAction.Pop ||
				action === StashAction.Branch) &&
			!!hash &&
			applied.has(hash)
		);
	}

	return { alreadyApplied, applied, recovery, reloadRef, remember };
}
