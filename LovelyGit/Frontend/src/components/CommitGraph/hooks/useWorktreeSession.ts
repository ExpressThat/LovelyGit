import { useLayoutEffect, useMemo, useRef, useState } from "react";
import type { RepositoryWorktreeItem } from "@/generated/types";
import { type ToastId, toast } from "@/lib/toast";

// A new visit to the same repository must not revive handlers from the first one.
export function useWorktreeSession(repositoryId: string | null) {
	const visit = useMemo(() => ({ repositoryId }), [repositoryId]);
	const active = useRef<typeof visit | null>(null);
	const pending = useRef<ToastId | null>(null);
	const [busyPath, setBusyPath] = useState<string | null>(null);
	const [createBranchName, setBranch] = useState<string | null>(null);
	const [lockTarget, setLock] = useState<RepositoryWorktreeItem | null>(null);
	const [dialogError, setDialogError] = useState<string | null>(null);

	useLayoutEffect(() => {
		active.current = visit;
		setBusyPath(null);
		setBranch(null);
		setLock(null);
		setDialogError(null);
		return () => {
			active.current = null;
			if (pending.current !== null) toast.dismiss(pending.current);
			pending.current = null;
		};
	}, [visit]);

	const current = () => active.current === visit && !!repositoryId;
	const ready = () => current() && pending.current === null;

	function begin(path: string, message: string) {
		if (!ready()) return null;
		const id = toast.loading(message);
		pending.current = id;
		setBusyPath(path);
		setDialogError(null);
		return id;
	}

	function finish() {
		if (!current()) return;
		pending.current = null;
		setBusyPath(null);
	}

	function setCreateBranchName(branch: string | null) {
		if (!ready()) return;
		setDialogError(null);
		setBranch(branch);
	}

	function setLockTarget(target: RepositoryWorktreeItem | null) {
		if (!ready()) return;
		setDialogError(null);
		setLock(target);
	}

	return {
		begin,
		finish,
		current,
		ready,
		busyPath,
		createBranchName,
		lockTarget,
		dialogError,
		setCreateBranchName,
		setLockTarget,
		setDialogError,
		closeCreate: () => setBranch(null),
		closeLock: () => setLock(null),
	};
}
