import { CloneRepositoryDialog } from "./CloneRepositoryDialog";
import { InitializeRepositoryDialog } from "./InitializeRepositoryDialog";
import { OpenRepoButton } from "./OpenRepoButton";
import { RecentRepositories } from "./RecentRepositories";

export function NewTab() {
	return (
		<div className="flex h-full min-h-0 flex-col items-center overflow-auto px-6 py-8">
			<div className="flex w-full max-w-2xl flex-wrap items-center justify-between gap-3">
				<div className="min-w-0 flex-1 basis-52">
					<h1 className="font-semibold text-lg">Open a repository</h1>
					<p className="text-muted-foreground text-sm">
						Choose a recent repository or add one from disk.
					</p>
				</div>
				<div className="flex max-w-full flex-wrap items-center gap-2">
					<InitializeRepositoryDialog />
					<OpenRepoButton />
					<CloneRepositoryDialog />
				</div>
			</div>
			<RecentRepositories />
		</div>
	);
}
