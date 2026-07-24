export const CHANGED_FILE_ROW_HEIGHT = 42;
export const MAX_VISIBLE_CHANGED_FILES = 10;

export function getChangedFileListHeight(fileCount: number) {
	return (
		Math.min(fileCount, MAX_VISIBLE_CHANGED_FILES) * CHANGED_FILE_ROW_HEIGHT
	);
}
