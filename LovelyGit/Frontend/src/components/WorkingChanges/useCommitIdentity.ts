import {
	useCallback,
	useEffect,
	useLayoutEffect,
	useMemo,
	useRef,
	useState,
} from "react";
import type { GitCommitIdentity } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { toast } from "@/lib/toast";

type Action = "save" | "clear";
type Visit = { repositoryId: string };
type Session = { visit: Visit; pending: boolean; writable: boolean };

export function useCommitIdentity(repositoryId: string) {
	const visit = useMemo(() => ({ repositoryId }), [repositoryId]);
	const active = useRef<Session | null>(null);
	const [identity, setIdentity] = useState<GitCommitIdentity | null>(null);
	const [error, setError] = useState<string | null>(null);
	const [failure, setFailure] = useState<string | null>(null);
	const [isLoading, setIsLoading] = useState(true);
	const [action, setAction] = useState<Action | null>(null);
	useLayoutEffect(() => {
		active.current = { visit, pending: false, writable: false };
		setIdentity(null);
		setError(null);
		setFailure(null);
		setAction(null);
		setIsLoading(true);
		return () => {
			active.current = null;
		};
	}, [visit]);

	const load = useCallback(async () => {
		const session = active.current;
		if (session?.visit !== visit || session.pending) return;
		session.pending = true;
		session.writable = false;
		setIdentity(null);
		setIsLoading(true);
		setError(null);
		setFailure(null);
		try {
			const response = await sendRequestWithResponse({
				commandType: "GetCommitIdentity",
				arguments: { repositoryId: visit.repositoryId },
			});
			if (active.current !== session) return;
			session.writable = true;
			setIdentity(response);
		} catch (caught) {
			if (active.current === session)
				setError(errorMessage(caught, "Could not read the commit identity"));
		} finally {
			if (active.current === session) {
				session.pending = false;
				setIsLoading(false);
			}
		}
	}, [visit]);
	useEffect(() => {
		void load();
	}, [load]);

	async function mutate(
		clearRepositoryOverride: boolean,
		name: string | null,
		email: string | null,
	) {
		const session = active.current;
		if (session?.visit !== visit || session.pending || !session.writable)
			return false;
		session.pending = true;
		setAction(clearRepositoryOverride ? "clear" : "save");
		setFailure(null);
		try {
			const response = await sendRequestWithResponse({
				commandType: "ManageCommitIdentity",
				arguments: { clearRepositoryOverride, email, name, repositoryId },
			});
			if (active.current !== session) return false;
			setIdentity(response);
			toast.success(
				clearRepositoryOverride
					? "Repository identity cleared"
					: "Repository commit identity saved",
			);
			return true;
		} catch (caught) {
			if (active.current !== session) return false;
			const message = errorMessage(
				caught,
				"Could not update the commit identity",
			);
			const timedOut = /timed out|timeout/i.test(message);
			if (
				timedOut ||
				/may have changed|refresh (before|and)|after saving|saved (folder|path|list)|different checkout|checkout changed|couldn’t verify|metadata is missing/i.test(
					message,
				)
			) {
				session.writable = false;
				setIdentity(null);
				setError(
					timedOut
						? "Git may still be running. Reload the identity to check the result before editing again."
						: /refresh|reload/i.test(message)
							? message
							: `${message} Reload the identity before making another change.`,
				);
			} else setFailure(message);
			return false;
		} finally {
			if (active.current === session) {
				session.pending = false;
				setAction(null);
			}
		}
	}
	return {
		visit,
		error,
		failure,
		identity,
		isLoading,
		isSaving: action !== null,
		action,
		load,
		clearFailure: () => setFailure(null),
		save: (name: string, email: string) => mutate(false, name, email),
		clear: () => mutate(true, null, null),
	};
}

function errorMessage(error: unknown, fallback: string) {
	if (!(error instanceof Error) || !error.message) return fallback;
	return error.message.replace(/\s+\(Parameter 'value'\)$/, "");
}
