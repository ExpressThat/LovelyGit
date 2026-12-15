import { useEffect, useRef, useState } from "react";
import { sendRequestWithResponse } from "@/lib/commands";
import { invalidateRepositoryView } from "@/lib/invalidateRepositoryView";
import { subscribeToRepositoryFailures } from "@/lib/repositoryCommandFailures";
import { subscribeToRepositoryEvent } from "@/lib/repositoryEvents";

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
		let locationChanged = false;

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
				if (!active || ready || locationChanged) return;
				ready = true;
				setAccess({ id: repositoryId, error: null, checking: false });
			} catch (error) {
				if (!active || locationChanged) return;
				ready = false;
				invalidateRepositoryView(repositoryId);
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
				if (active && locationChanged) {
					locationChanged = false;
					void check();
				}
			}
		};

		const stopWatching = subscribeToRepositoryEvent(
			repositoryId,
			"RepositoryLocationChanged",
			() => {
				if (!active) return;
				if (ready) {
					ready = false;
					invalidateRepositoryView(repositoryId);
					setAccess(null);
				}
				if (pending) locationChanged = true;
				else void check();
			},
		);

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
			stopWatching();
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
