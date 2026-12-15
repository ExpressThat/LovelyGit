import type { CommitGraphResponse, CommitGraphRow } from "@/generated/types";
import { session } from "./commitGraphSession";
import { compactCommitGraphRow } from "./compactCommitGraphRow";

export function applyCommitGraphResponse(
	response: CommitGraphResponse,
	requiredLength: number,
	pageSize: number,
) {
	const start = session.loadedRowCount;
	const end = start + response.rows.length;
	const hasMore = response.hasMore && response.rows.length > 0;
	if (
		response.rows.length > pageSize ||
		(hasMore &&
			(!response.nextCursor?.trim() ||
				response.nextCursor === session.nextCursor)) ||
		(!response.hasMore && response.totalRows !== end) ||
		response.rows.some(
			(row, index) => row.rowIndex !== start + index || !row.commit?.hash,
		)
	) {
		throw new Error("Received an invalid history page. Try loading it again.");
	}

	// A refreshed first page replaces the preview, including moved or deleted refs.
	// Prepare all rows before making any of the new page visible.
	for (const row of response.rows) compactCommitGraphRow(row);
	const nextRows = start === 0 ? [] : session.rows;
	let nextRefRows =
		start === 0 ? new Map<string, CommitGraphRow>() : session.refRowsByHash;
	let copiedRefRows = start === 0;
	for (const compactRow of response.rows) {
		nextRows[compactRow.rowIndex] = compactRow;
		const updatesRefIndex =
			compactRow.commit.refs.length > 0 ||
			nextRefRows.has(compactRow.commit.hash);
		if (updatesRefIndex) {
			if (!copiedRefRows) {
				nextRefRows = new Map(nextRefRows);
				copiedRefRows = true;
			}
			if (compactRow.commit.refs.length > 0) {
				nextRefRows.set(compactRow.commit.hash, compactRow);
			} else {
				nextRefRows.delete(compactRow.commit.hash);
			}
		}
	}
	session.unavailableCommitHash =
		response.unavailableCommitHash ??
		(start === 0 ? null : session.unavailableCommitHash);
	session.nextCursor = hasMore ? response.nextCursor : null;
	session.hasMore = hasMore;
	session.currentBranchName = response.currentBranchName ?? null;
	session.remotePrefixes = response.remotePrefixes;
	session.remoteRepositoryUrl = response.remoteRepositoryUrl;
	session.refRowsByHash = nextRefRows;
	session.rows = nextRows;
	session.loadedRowCount = end;
	session.laneCount = start
		? Math.max(session.laneCount, response.laneCount)
		: response.laneCount;
	session.totalRows = hasMore
		? Math.max(session.totalRows, nextRows.length + pageSize, requiredLength)
		: end;
}
