import { type RefObject, useId, useState } from "react";
import { CommitSignatureBadge } from "@/components/CommitSignatureBadge";
import { ChevronDown } from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import type { CommitDetailsResponse } from "@/generated/types";
import {
	gitTextForAccessibleName,
	gitTextForDisplay,
} from "@/lib/gitTextDisplay";
import { motion, useReducedMotion } from "@/lib/motion";
import { cn } from "@/lib/utils";
import { shortHash } from "../CommitGraph/utils/format";
import { CommitDetailsCopyButtons } from "./CommitDetailsCopyButtons";
import { CommitDetailsDate } from "./CommitDetailsDate";

const longSubjectLength = 160;
const longIdentityLength = 120;

export function CommitDetailsHeader({
	details,
	headingRef,
}: {
	details: CommitDetailsResponse;
	headingRef: RefObject<HTMLHeadingElement | null>;
}) {
	const [expanded, setExpanded] = useState(false);
	const reduceMotion = useReducedMotion();
	const subjectId = useId();
	const identityId = useId();
	const rawTitle = commitTitle(details.subject, details.message);
	const title = gitTextForDisplay(rawTitle);
	const accessibleTitle = gitTextForAccessibleName(rawTitle);
	const author = gitTextForDisplay(details.author);
	const email = gitTextForDisplay(details.email || "unknown");
	const accessibleAuthor = gitTextForAccessibleName(details.author);
	const accessibleEmail = gitTextForAccessibleName(details.email || "unknown");
	const hasLongMetadata =
		title.length > longSubjectLength ||
		author.length + email.length > longIdentityLength;
	const collapsed = hasLongMetadata && !expanded;

	return (
		<section className="space-y-2">
			<div className="flex min-w-0 items-center gap-2 text-xs text-muted-foreground">
				<span className="font-mono">{shortHash(details.hash)}</span>
				<CommitDetailsDate seconds={details.date} />
				<CommitSignatureBadge kind={details.signatureKind} />
			</div>
			<h3
				aria-label={accessibleTitle}
				className={cn(
					"break-words text-base font-semibold leading-snug text-foreground outline-none [overflow-wrap:anywhere]",
					collapsed && "line-clamp-3",
				)}
				id={subjectId}
				ref={headingRef}
				tabIndex={-1}
			>
				{title}
			</h3>
			{/* A fieldset would misrepresent read-only commit metadata. */}
			{/* biome-ignore lint/a11y/useSemanticElements: this named group exposes both visual fields as one announcement. */}
			<div
				aria-label={`Author: ${accessibleAuthor}, email: ${accessibleEmail}`}
				className={cn(
					"break-words text-xs text-muted-foreground [overflow-wrap:anywhere]",
					collapsed && "line-clamp-2",
				)}
				id={identityId}
				role="group"
			>
				<span aria-hidden="true">
					{author} &lt;{email}&gt;
				</span>
			</div>
			{hasLongMetadata ? (
				<Button
					aria-controls={`${subjectId} ${identityId}`}
					aria-expanded={expanded}
					className="h-6 gap-1 px-1.5 text-muted-foreground"
					onClick={() => setExpanded((current) => !current)}
					size="xs"
					type="button"
					variant="ghost"
				>
					{expanded ? "Collapse metadata" : "Show full metadata"}
					<motion.span
						animate={{ rotate: expanded ? 180 : 0 }}
						transition={{ duration: reduceMotion ? 0 : 0.15 }}
					>
						<ChevronDown aria-hidden="true" className="size-3" />
					</motion.span>
				</Button>
			) : null}
			<CommitDetailsCopyButtons details={details} />
		</section>
	);
}

function commitTitle(subject: string, message: string) {
	if (subject.trim().length > 0) return subject;
	return message.trim().length > 0
		? "(no commit subject)"
		: "(no commit message)";
}
