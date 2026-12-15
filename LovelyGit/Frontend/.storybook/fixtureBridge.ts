import type { KnownGitRepository } from "@/generated/types";
import type {
	NativeMessageTypesWithRequest,
	NativeRequestBodies,
} from "@/lib/nativeMessaging/types";
import { commit, repositoryRefs } from "../stories/fixtures/commit";

export const sampleRepository: KnownGitRepository = {
	id: "e44a3bd7-b2ee-48d9-8cbb-90d2219bfe31",
	name: "Harbor",
	path: "Z:/Work/Harbor",
};

// This entry point replaces the desktop bridge only in the story renderer.
// Unsupported actions fail locally even if a desktop host is running.
export async function requestNativeMessage(
	command: NativeMessageTypesWithRequest,
	body: unknown,
) {
	switch (command) {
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
		case "GetCommitDetails":
			return commit;
		case "GetRepositoryRefs":
			return repositoryRefs;
		case "KnownGitRepositorys":
			return {
				repositories: [sampleRepository],
				compactRepositoriesGzipBase64: null,
			};
		case "GetAllSettings":
			return { CurrentGitRepositoryId: sampleRepository.id };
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

export function subscribeNativeMessage() {
	return () => {};
}
