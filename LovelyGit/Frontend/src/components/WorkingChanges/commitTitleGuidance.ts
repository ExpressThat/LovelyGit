export const COMMIT_TITLE_LIMIT = 72;

export function commitTitleGuidance(remaining: number) {
	return remaining >= 0
		? `${remaining} recommended title characters remaining.`
		: `${Math.abs(remaining)} characters over the recommended 72-character title length.`;
}
