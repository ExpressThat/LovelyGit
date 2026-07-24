import { Signature } from "@/components/icons/lovelyIcons";
import type { CommitSignatureKind } from "@/generated/types";

export function CommitSignatureBadge({
	compact = false,
	kind,
}: {
	compact?: boolean;
	kind: CommitSignatureKind;
}) {
	if (kind === "None") return null;
	const signatureType = kind === "Unknown" ? null : labelFor(kind);
	const label = signatureType
		? `${signatureType} signature present; cryptographic verification not performed`
		: "Signature present; type unknown; cryptographic verification not performed";
	return (
		<span
			aria-label={label}
			className="inline-flex shrink-0 items-center gap-1 rounded-full border border-border bg-muted px-1.5 py-0.5 text-[10px] font-medium text-muted-foreground"
			title={label}
			role="img"
		>
			<Signature aria-hidden="true" className="size-3" />
			{compact ? null : (
				<span>
					{signatureType
						? `${signatureType} · unverified`
						: "Signature · unverified"}
				</span>
			)}
		</span>
	);
}

function labelFor(kind: Exclude<CommitSignatureKind, "None" | "Unknown">) {
	return kind === "OpenPgp" ? "OpenPGP" : kind === "Ssh" ? "SSH" : "X.509";
}
