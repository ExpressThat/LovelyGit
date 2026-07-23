import { ExternalLink } from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import { openRemoteWebResource } from "./RepositoryCommands";

export function RemoteWebActionControl({
	repositoryId,
}: {
	repositoryId: string | null;
}) {
	return (
		<Button
			aria-label="Open repository on remote website"
			className="h-9 px-3 max-[1100px]:px-2"
			disabled={!repositoryId}
			onClick={() => {
				if (repositoryId)
					void openRemoteWebResource(repositoryId, "Repository");
			}}
			size="sm"
			title={
				repositoryId
					? "Open repository on remote website"
					: "Select a repository first"
			}
			type="button"
			variant="ghost"
		>
			<ExternalLink aria-hidden="true" className="size-5" />
			<span className="max-[1100px]:sr-only">Remote</span>
		</Button>
	);
}
