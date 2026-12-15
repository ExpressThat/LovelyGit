import { decodeGzipBase64 } from "@/components/CommitFileDiff/compactPayloadCompression";
import type {
	KnownGitRepositoriesResponse,
	KnownGitRepository,
} from "@/generated/types";

export async function expandKnownRepositories(
	response: KnownGitRepositoriesResponse,
): Promise<KnownGitRepository[]> {
	const list: unknown = response?.compactRepositoriesGzipBase64
		? JSON.parse(await decodeGzipBase64(response.compactRepositoriesGzipBase64))
		: response?.repositories;
	if (!Array.isArray(list) || !list.every(isRepository)) {
		throw new Error("The repository list is invalid. Try loading it again.");
	}
	return list;
}

function isRepository(value: unknown): value is KnownGitRepository {
	if (!value || typeof value !== "object") return false;
	const item = value as Partial<KnownGitRepository>;
	return (
		typeof item.id === "string" &&
		item.id.length > 0 &&
		(item.name === null || typeof item.name === "string") &&
		(item.path === null || typeof item.path === "string")
	);
}
