import { useEffect, useRef, useState } from "react";
import type { CloneRepositoryProgressNotification } from "@/generated/types";
import {
	sendRequestWithResponse,
	subscribeToServerEvent,
} from "@/lib/commands";
import { nativeDialogTimeoutMs } from "@/lib/nativeDialogTimeout";
import { useRepositoryContext } from "@/lib/repositoryContext";
import { toast } from "@/lib/toast";
import { inferCloneDirectoryName } from "./CloneRepositoryHelpers";

const cloneTimeoutMs = 12 * 60 * 60 * 1000;
type CloneStatus = "idle" | "cloning" | "canceling";
type CloneOperation = {
	id: string;
	cancelRequested: boolean;
	progress: CloneRepositoryProgressNotification;
};

export function useCloneRepository() {
	const repositories = useRepositoryContext();
	const activeClone = useRef<CloneOperation | null>(null);
	const [directoryName, setDirectoryName] = useState("");
	const [directoryNameEdited, setDirectoryNameEdited] = useState(false);
	const [open, setOpen] = useState(false);
	const [parentPath, setParentPath] = useState("");
	const [progress, setProgress] =
		useState<CloneRepositoryProgressNotification | null>(null);
	const [recurseSubmodules, setRecurseSubmodules] = useState(false);
	const [remoteUrl, setRemoteUrl] = useState("");
	const [shallow, setShallow] = useState(false);
	const [status, setStatus] = useState<CloneStatus>("idle");
	const isBusy = status !== "idle";
	const canClone = Boolean(
		remoteUrl.trim() && parentPath.trim() && directoryName.trim() && !isBusy,
	);

	useEffect(
		() =>
			subscribeToServerEvent("CloneRepositoryProgress", (notification) => {
				const operation = activeClone.current;
				if (
					operation &&
					notification.operationId === operation.id &&
					!operation.cancelRequested
				) {
					operation.progress = notification;
					setProgress(notification);
				}
			}),
		[],
	);

	const updateRemoteUrl = (value: string) => {
		setRemoteUrl(value);
		if (!directoryNameEdited) setDirectoryName(inferCloneDirectoryName(value));
	};
	const updateDirectoryName = (value: string) => {
		setDirectoryNameEdited(true);
		setDirectoryName(value);
	};
	const chooseDestination = async () => {
		try {
			const result = await sendRequestWithResponse(
				{ commandType: "ChooseCloneDestination" },
				{ timeoutMs: nativeDialogTimeoutMs },
			);
			if (result?.parentPath) setParentPath(result.parentPath);
		} catch (error) {
			toast.error(
				error instanceof Error
					? error.message
					: "Could not choose a destination folder.",
			);
		}
	};

	const resetForm = () => {
		setRemoteUrl("");
		setParentPath("");
		setDirectoryName("");
		setDirectoryNameEdited(false);
		setShallow(false);
		setRecurseSubmodules(false);
		setProgress(null);
	};
	const cloneRepository = async () => {
		if (!canClone || activeClone.current) return;

		const operationId = crypto.randomUUID();
		const preparing = {
			message: "Preparing destination",
			operationId,
			phasePercent: null,
			percent: null,
			stage: "Preparing",
		};
		const operation: CloneOperation = {
			id: operationId,
			cancelRequested: false,
			progress: preparing,
		};
		activeClone.current = operation;
		setProgress(preparing);
		setStatus("cloning");
		try {
			const repository = await sendRequestWithResponse(
				{
					arguments: {
						directoryName: directoryName.trim(),
						operationId,
						parentPath: parentPath.trim(),
						recurseSubmodules,
						remoteUrl: remoteUrl.trim(),
						shallow,
					},
					commandType: "CloneRepository",
				},
				{ timeoutMs: cloneTimeoutMs },
			);
			repositories.reconcileRepository(repository);
			await repositories.setCurrentRepositoryId(repository.id);
			setOpen(false);
			toast.success(`Cloned ${repository.name || directoryName.trim()}`);
			resetForm();
		} catch (error) {
			if (
				operation.cancelRequested &&
				error instanceof Error &&
				/^Clone canceled\.?$/.test(error.message)
			) {
				toast.info("Clone canceled");
			} else {
				toast.error(
					error instanceof Error ? error.message : "Repository clone failed.",
				);
			}
		} finally {
			activeClone.current = null;
			setProgress(null);
			setStatus("idle");
		}
	};

	const cancelClone = async () => {
		const operation = activeClone.current;
		if (!operation || operation.cancelRequested || status !== "cloning") return;

		operation.cancelRequested = true;
		setStatus("canceling");
		setProgress((current) =>
			current
				? { ...current, message: "Stopping clone…", stage: "Canceling" }
				: current,
		);
		try {
			await sendRequestWithResponse({
				arguments: { operationId: operation.id },
				commandType: "CancelCloneRepository",
			});
		} catch (error) {
			if (activeClone.current !== operation) return;
			operation.cancelRequested = false;
			setProgress(operation.progress);
			setStatus("cloning");
			toast.error(
				error instanceof Error ? error.message : "Could not cancel the clone.",
			);
		}
	};

	return {
		canClone,
		cancelClone,
		chooseDestination,
		cloneRepository,
		directoryName,
		isBusy,
		open,
		parentPath,
		progress,
		recurseSubmodules,
		remoteUrl,
		setOpen,
		setParentPath,
		setRecurseSubmodules,
		setShallow,
		shallow,
		status,
		updateDirectoryName,
		updateRemoteUrl,
	};
}
