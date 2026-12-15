import {
	createContext,
	type ReactNode,
	useCallback,
	useContext,
	useEffect,
	useMemo,
	useRef,
	useState,
} from "react";
import type { KnownGitRepository } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import {
	type CommitDraft,
	forgetCommitDraft,
	withRepositoryClose,
} from "@/lib/commitDrafts";
import { invalidateRepositoryView } from "@/lib/invalidateRepositoryView";
import { expandKnownRepositories } from "@/lib/knownRepositoriesPayload";
import {
	getSetting,
	initSettingsStore,
	setSetting,
	useSetting,
} from "@/lib/settings/settingsStore";

type RepositoryContextValue = {
	closeRepository: (
		repositoryId: string,
		confirmed?: CommitDraft,
		fallbackId?: string,
	) => Promise<void>;
	currentRepository: KnownGitRepository | null;
	currentRepositoryId: string | null;
	isLoadingRepositories: boolean;
	repositoryListError: string | null;
	reconcileRepository: (repository: KnownGitRepository) => void;
	reconcileMovedRepository: (
		repository: KnownGitRepository,
		previousPath: string,
	) => void;
	reconcileRepositoryRemoval: (repositoryId: string) => void;
	reloadRepositories: () => Promise<void>;
	repositories: KnownGitRepository[];
	setCurrentRepositoryId: (repositoryId: string | null) => Promise<void>;
};

const RepositoryContext = createContext<RepositoryContextValue | null>(null);

export function RepositoryProvider({ children }: { children: ReactNode }) {
	const storedCurrentRepositoryId = useSetting("CurrentGitRepositoryId");
	const [repositories, setRepositories] = useState<KnownGitRepository[]>([]);
	const [hasLoadedRepositories, setHasLoadedRepositories] = useState(false);
	const [isLoadingRepositories, setIsLoadingRepositories] = useState(true);
	const [repositoryListError, setRepositoryListError] = useState<string | null>(
		null,
	);
	const pendingChanges = useRef<Map<string, KnownGitRepository | null> | null>(
		null,
	);

	const reloadRepositories = useCallback(async () => {
		// A list read and native add/remove commands can complete in either order.
		const changes = new Map<string, KnownGitRepository | null>();
		pendingChanges.current = changes;
		setIsLoadingRepositories(true);
		try {
			const response = await sendRequestWithResponse({
				commandType: "KnownGitRepositorys",
			});
			let knownRepositories = await expandKnownRepositories(response);
			if (pendingChanges.current !== changes) return;
			for (const [id, repository] of changes) {
				knownRepositories = repository
					? upsertRepository(knownRepositories, repository)
					: knownRepositories.filter((item) => item.id !== id);
			}
			setRepositories(knownRepositories);
			setHasLoadedRepositories(true);
			setRepositoryListError(null);
		} catch (error) {
			if (pendingChanges.current !== changes) return;
			setRepositoryListError(
				error instanceof Error && error.message
					? error.message
					: "The repository list could not be loaded.",
			);
			throw error;
		} finally {
			if (pendingChanges.current === changes) {
				pendingChanges.current = null;
				setIsLoadingRepositories(false);
			}
		}
	}, []);

	const reconcileRepositoryRemoval = useCallback((repositoryId: string) => {
		forgetCommitDraft(repositoryId);
		invalidateRepositoryView(repositoryId);
		pendingChanges.current?.set(repositoryId, null);
		setRepositories((current) =>
			current.filter((repository) => repository.id !== repositoryId),
		);
	}, []);
	const closeRepository = useCallback(
		(repositoryId: string, confirmed?: CommitDraft, fallbackId?: string) =>
			withRepositoryClose(repositoryId, confirmed, async () => {
				await sendRequestWithResponse({
					commandType: "RemoveKnownGitRepositorys",
					arguments: {
						knownRepositoryId: repositoryId,
					},
				});

				if (fallbackId && getSetting("CurrentGitRepositoryId") === repositoryId)
					await setSetting("CurrentGitRepositoryId", fallbackId);
				reconcileRepositoryRemoval(repositoryId);
			}),
		[reconcileRepositoryRemoval],
	);
	const reconcileRepository = useCallback((repository: KnownGitRepository) => {
		invalidateRepositoryView(repository.id);
		pendingChanges.current?.set(repository.id, repository);
		setRepositories((current) => upsertRepository(current, repository));
	}, []);

	const reconcileMovedRepository = useCallback(
		(repository: KnownGitRepository, previousPath: string) => {
			// A late response must never recreate a tab closed while the move was in flight.
			const changes = pendingChanges.current;
			const pending = changes?.get(repository.id);
			if (pending === null || (pending && pending.path !== previousPath))
				return;
			changes?.set(repository.id, repository);
			invalidateRepositoryView(repository.id);
			setRepositories((current) =>
				current.map((item) =>
					item.id === repository.id && item.path === previousPath
						? repository
						: item,
				),
			);
		},
		[],
	);

	useEffect(() => {
		void initSettingsStore();
		void reloadRepositories().catch(() => undefined);
	}, [reloadRepositories]);

	const currentRepository = useMemo(
		() =>
			repositories.find(
				(repository) => repository.id === storedCurrentRepositoryId,
			) ?? null,
		[storedCurrentRepositoryId, repositories],
	);
	const currentRepositoryId = resolveCurrentRepositoryId(
		storedCurrentRepositoryId,
		currentRepository,
		hasLoadedRepositories,
	);

	useEffect(() => {
		if (
			hasLoadedRepositories &&
			storedCurrentRepositoryId &&
			!currentRepository
		) {
			void setSetting("CurrentGitRepositoryId", null);
		}
	}, [currentRepository, hasLoadedRepositories, storedCurrentRepositoryId]);

	const value = useMemo<RepositoryContextValue>(
		() => ({
			currentRepository,
			currentRepositoryId,
			closeRepository,
			isLoadingRepositories,
			repositoryListError,
			reconcileRepository,
			reconcileMovedRepository,
			reconcileRepositoryRemoval,
			reloadRepositories,
			repositories,
			setCurrentRepositoryId: (repositoryId) =>
				setSetting("CurrentGitRepositoryId", repositoryId),
		}),
		[
			closeRepository,
			currentRepository,
			currentRepositoryId,
			isLoadingRepositories,
			repositoryListError,
			reconcileRepository,
			reconcileMovedRepository,
			reconcileRepositoryRemoval,
			reloadRepositories,
			repositories,
		],
	);

	return (
		<RepositoryContext.Provider value={value}>
			{children}
		</RepositoryContext.Provider>
	);
}

export function upsertRepository(
	repositories: KnownGitRepository[],
	repository: KnownGitRepository,
) {
	const existingIndex = repositories.findIndex(
		(current) => current.id === repository.id,
	);
	if (existingIndex < 0) return [...repositories, repository];
	if (repositories[existingIndex] === repository) return repositories;

	const nextRepositories = [...repositories];
	nextRepositories[existingIndex] = repository;
	return nextRepositories;
}

export function resolveCurrentRepositoryId(
	storedRepositoryId: string | null,
	currentRepository: KnownGitRepository | null,
	hasLoadedRepositories: boolean,
) {
	if (!hasLoadedRepositories) return storedRepositoryId;
	return currentRepository?.id ?? null;
}

export function useRepositoryContext() {
	const context = useContext(RepositoryContext);
	if (!context) {
		throw new Error(
			"useRepositoryContext must be used within a RepositoryProvider",
		);
	}

	return context;
}
