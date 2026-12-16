import {
	Download,
	RefreshCw,
	Sparkles,
	Trash2,
} from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import type { GitLfsAction } from "@/generated/types";

const controls = [
	{ action: "Fetch", icon: Download, label: "Fetch objects" },
	{ action: "Pull", icon: RefreshCw, label: "Pull objects" },
	{ action: "Prune", icon: Trash2, label: "Prune cache" },
] as const;

export function LfsActions({
	available,
	initialized,
	busy,
	onAction,
}: {
	available: boolean;
	initialized: boolean;
	busy: boolean;
	onAction: (action: Exclude<GitLfsAction, "Track" | "Untrack">) => void;
}) {
	const ready = available && initialized;
	const disabled = !available || busy;
	return (
		<>
			<div className="flex flex-wrap items-center gap-3 rounded-lg border bg-card p-3">
				<div className="grid size-9 place-items-center rounded-full bg-primary/10 text-primary">
					<Sparkles aria-hidden="true" className="size-4" />
				</div>
				<div className="min-w-36 flex-1">
					<p className="font-medium text-sm">
						{!available
							? "Git LFS is unavailable"
							: ready
								? "Git LFS is ready"
								: "Git LFS needs initialization"}
					</p>
					<p className="text-muted-foreground text-xs">
						{!available
							? "Install Git LFS or use the Git distribution bundled with LovelyGit."
							: ready
								? "The repository-local pre-push hook is installed."
								: "Install hooks for this repository only."}
					</p>
				</div>
				<Button
					disabled={disabled}
					onClick={() => onAction("Install")}
					size="sm"
					variant="outline"
				>
					{ready ? "Reinstall hooks" : "Initialize"}
				</Button>
			</div>
			<div className="grid grid-cols-[repeat(auto-fit,minmax(min(100%,8.5rem),1fr))] gap-2">
				{controls.map(({ action, icon: Icon, label }) => (
					<Button
						key={action}
						disabled={disabled}
						onClick={() => onAction(action)}
						variant="outline"
					>
						<Icon aria-hidden="true" /> {label}
					</Button>
				))}
			</div>
		</>
	);
}
