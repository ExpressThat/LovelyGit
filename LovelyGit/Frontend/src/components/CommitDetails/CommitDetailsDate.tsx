import { datePresentation } from "../CommitGraph/utils/format";

const invalidTimestampDescription =
	"Git timestamp falls outside the supported date range.";

export function CommitDetailsDate({ seconds }: { seconds: number }) {
	const date = datePresentation(seconds);
	if (!date.valid) {
		return (
			<span
				aria-label="Invalid commit timestamp"
				role="note"
				title={invalidTimestampDescription}
			>
				{date.label}
			</span>
		);
	}
	return (
		<time dateTime={date.dateTime} title={`Canonical time: ${date.dateTime}`}>
			{date.label}
		</time>
	);
}
