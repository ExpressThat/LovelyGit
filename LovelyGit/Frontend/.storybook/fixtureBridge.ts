import type {
	KnownGitRepository,
	RepositoryWorktreeItem,
} from "@/generated/types";
import type {
	NativeMessageTypesWithRequest,
	NativeRequestBodies,
	NativeSubscriber,
} from "@/lib/nativeMessaging/types";
import { invalidateRepositoryRefs } from "@/lib/repositoryRefsCache";
import { status as syncStatus } from "@/test/remoteSync";
import { graphResponse } from "../stories/fixtures/graph";
import { bisectRequest } from "./bisectFixture";
import { searchHistory } from "./commitSearchFixture";
import { diffRequest } from "./diffFixture";
import { operationRequest } from "./operationFixture";
import { patchRequest } from "./patchFixture";
import { inspectionDetails, manageStash, stashRefs } from "./stashFixture";
import { checkoutTag, reviewTag } from "./tagCheckoutFixture";
import { discardFiles, workingTreeRequest } from "./workingTreeFixture";
export const slowCommitRepositoryId = "39c07fab-a19f-4c16-964c-355a5fe828aa";

export const sampleRepository: KnownGitRepository = {
	id: "e44a3bd7-b2ee-48d9-8cbb-90d2219bfe31",
	name: "Harbor",
	path: "Z:/Work/Harbor",
};

let savedRepositories = async () => [sampleRepository];

export function setSavedRepositoryFixture(load: typeof savedRepositories) {
	const previous = savedRepositories;
	savedRepositories = load;
	return () => {
		savedRepositories = previous;
	};
}

// This entry point replaces the desktop bridge only in the story renderer.
// Unsupported actions fail locally even if a desktop host is running.
export async function requestNativeMessage(
	command: NativeMessageTypesWithRequest,
	body: unknown,
) {
	const comparison = patchRequest(command, body) ?? diffRequest(command, body);
	if (comparison) return comparison;
	switch (command) {
		case "CheckoutTag":
			return checkoutTag(body);
		case "ReviewTagCheckout":
			return reviewTag(body);
		case "GetWorkingTreeChangeSummary":
		case "GetWorkingTreeChangesPage":
			return workingTreeRequest(command, body);
		case "GetBisectState":
		case "ManageBisect":
			return bisectRequest(command, body);
		case "ReviewWorkingTreeDiscard":
			return { review: "fixture-review" };
		case "DiscardWorkingTreeChanges":
			return discardFiles(body, sampleRepository.id);
		case "ManageWorktree": {
			const args = body as NativeRequestBodies["ManageWorktree"];
			if (
				args.action !== "Remove" ||
				args.worktreePath !== sampleRepository.path ||
				args.expectedWorktreeId !== sampleRepository.id ||
				args.expectedWorktreeHead !== "ref: refs/heads/review"
			)
				throw new Error("Unexpected worktree or saved repository.");
			if (!args.force) throw new Error("The worktree contains changes.");
			return sampleRepository;
		}
		case "CheckRepositoryAvailability":
			if (!connected)
				throw new Error("The drive containing this repository is offline.");
			return {};
		case "ChooseMovedRepository":
			return { parentPath: "Z:/Moved/Harbor" };
		case "ReconnectRepository": {
			const { knownRepositoryId, expectedPath, newPath } =
				body as NativeRequestBodies["ReconnectRepository"];
			if (
				knownRepositoryId !== sampleRepository.id ||
				expectedPath !== sampleRepository.path
			) {
				throw new Error("The saved path changed.");
			}
			if (newPath !== "Z:/Moved/Harbor") {
				throw new Error("The selected folder is missing or inaccessible.");
			}
			return { ...sampleRepository, path: newPath };
		}
		case "CloneRepository":
		case "InitializeRepository": {
			const { directoryName, parentPath } =
				body as NativeRequestBodies[typeof command];
			if (`${parentPath}/${directoryName}` === sampleRepository.path) {
				return sampleRepository;
			}
			return {
				id: "41372440-172c-477c-a06e-c7a9797aedcd",
				name: directoryName,
				path: `${parentPath}/${directoryName}`,
			} satisfies KnownGitRepository;
		}
		case "GetRepositoryOperationState":
		case "AbortRepositoryOperation":
		case "ContinueRepositoryOperation":
			return operationRequest(command, body);
		case "GetCommitIdentity":
			return {
				name: "Quinn Ellis",
				email: "quinn@example.invalid",
				nameSource: "Repository",
				emailSource: "Repository",
				isComplete: true,
				hasRepositoryOverride: true,
			};
		case "GetHeadCommitMessage":
			return {
				headReference: "refs/heads/harbor",
				hash: "a".repeat(40),
				firstParentHash: "b".repeat(40),
				parentCount: 1,
				title: "Update harbor map",
				body: "Add the west pier.",
			};
		case "CommitStagedChanges": {
			const { amend, expectedHeadHash, repositoryId } =
				body as NativeRequestBodies["CommitStagedChanges"];
			if (repositoryId === slowCommitRepositoryId)
				throw new Error(
					"Timed out waiting for 'CommitStagedChanges' response.",
				);
			if (amend && expectedHeadHash !== "b".repeat(40))
				throw new Error(
					"HEAD changed since you opened the preview. Turn Amend off and on to review the latest commit.",
				);
			return {};
		}
		case "SearchCommits":
			return searchHistory(body as NativeRequestBodies["SearchCommits"]);
		case "CommitGraph":
			return historySource();
		case "GetCommitDetails":
			return inspectionDetails(body);
		case "GetRemoteSyncStatus":
			return syncStatus(0, incoming);
		case "GetRepositoryRefs":
			if (
				(body as NativeRequestBodies["GetRepositoryRefs"]).knownRepositoryId ===
				liveWorktreeId
			)
				return { ...stashRefs(body), worktrees: liveRows };
			return stashRefs(body);
		case "ManageStash":
			return manageStash(body);
		case "KnownGitRepositorys":
			return {
				repositories: await savedRepositories(),
				compactRepositoriesGzipBase64: null,
			};
		case "GetAllSettings":
			return { CurrentGitRepositoryId: sampleRepository.id };
		case "CancelCommitSearch":
		case "SetSetting":
		case "SetMultipleSettings":
		case "RemoveKnownGitRepositorys":
			return {};
		case "ChooseCloneDestination":
		case "ChooseRepositoryDestination":
		case "AddKnownGitRepositorys":
			return null;
		default:
			throw new Error(`Storybook has no fixture for ${command}.`);
	}
}

let historySource: typeof graphResponse = graphResponse;

export function setHistorySource(source: typeof graphResponse = graphResponse) {
	historySource = source;
}

type LocationListener = NativeSubscriber<"RepositoryLocationChanged">;
type WorktreeListener = NativeSubscriber<"WorktreesChanged">;
const worktreeListeners = new Set<WorktreeListener>();
export const liveWorktreeId = "9150486c-a744-4452-96d0-26836e471b40";
let liveRows: RepositoryWorktreeItem[] = [];

export function setLiveWorktrees(rows: RepositoryWorktreeItem[]) {
	liveRows = rows;
	for (const listener of worktreeListeners) {
		listener({
			messageId: "worktrees-change",
			success: true,
			body: { repositoryId: liveWorktreeId, worktrees: rows },
			error: null,
			metrics: null,
		});
	}
}

export function seedLiveWorktrees(rows: RepositoryWorktreeItem[]) {
	invalidateRepositoryRefs(liveWorktreeId);
	liveRows = rows;
	return () => {
		liveRows = [];
		invalidateRepositoryRefs(liveWorktreeId);
	};
}

const locationListeners = new Set<LocationListener>();
let connected = true;
let incoming = 2;

export function setDriveConnected(value: boolean, behindCount = 2) {
	incoming = behindCount;
	connected = value;
	for (const listener of locationListeners) {
		listener({
			messageId: "drive-change",
			success: true,
			body: { repositoryId: sampleRepository.id },
			error: null,
			metrics: null,
		});
	}
}

export function subscribeNativeMessage(
	name: string,
	listener: LocationListener | WorktreeListener,
) {
	if (name === "WorktreesChanged") {
		const worktrees = listener as WorktreeListener;
		worktreeListeners.add(worktrees);
		return () => {
			worktreeListeners.delete(worktrees);
		};
	}
	if (name !== "RepositoryLocationChanged") return () => {};
	const location = listener as LocationListener;
	locationListeners.add(location);
	return () => {
		locationListeners.delete(location);
	};
}
