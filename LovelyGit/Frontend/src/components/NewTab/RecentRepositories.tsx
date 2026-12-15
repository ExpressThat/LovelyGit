import { useId, useMemo, useState } from "react";
import { Search } from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { useRepositoryContext } from "@/lib/repositoryContext";
import { RecentRepositoryRow } from "./RecentRepositoryRow";
import { filterRepositories } from "./RepositorySearch";
import { VirtualRecentRepositoryList } from "./VirtualRecentRepositoryList";

const VIRTUAL_REPOSITORY_THRESHOLD = 30;

export function RecentRepositories() {
	const {
		closeRepository,
		repositories,
		setCurrentRepositoryId,
		isLoadingRepositories,
		repositoryListError,
		reloadRepositories,
	} = useRepositoryContext();
	const searchId = useId();
	const [query, setQuery] = useState("");
	const filtered = useMemo(
		() => filterRepositories(repositories, query),
		[query, repositories],
	);

	if (!repositories.length && !repositoryListError && !isLoadingRepositories) {
		return null;
	}

	return (
		<section
			className="mt-5 w-full min-w-0 max-w-2xl"
			aria-label="Recent repositories"
		>
			{repositoryListError && (
				<div className="mb-3 flex flex-wrap items-center gap-3 rounded-lg border bg-card p-3 text-sm">
					<div
						role="alert"
						className="min-w-0 flex-1 basis-48 [overflow-wrap:anywhere]"
					>
						<p className="font-semibold">Couldn’t load recent repositories</p>
						<p className="mt-1 text-muted-foreground">{repositoryListError}</p>
					</div>
					<Button
						disabled={isLoadingRepositories}
						aria-label="Retry loading repositories"
						onClick={() => void reloadRepositories().catch(() => undefined)}
						variant="secondary"
					>
						{isLoadingRepositories ? "Retrying…" : "Try again"}
					</Button>
				</div>
			)}
			{!repositories.length && isLoadingRepositories && (
				<p role="status" className="text-sm text-muted-foreground">
					Loading repositories…
				</p>
			)}
			{repositories.length > 0 && (
				<>
					<div className="mb-2 flex items-center justify-between gap-3">
						<h2 className="font-semibold text-sm">Recent repositories</h2>
						<span
							role="status"
							aria-atomic="true"
							className="text-muted-foreground text-xs"
						>
							{filtered.length} of {repositories.length}
						</span>
					</div>
					<label className="relative mb-3 block" htmlFor={searchId}>
						<span className="sr-only">Search repositories</span>
						<Search
							aria-hidden="true"
							className="absolute left-2 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
						/>
						<Input
							autoComplete="off"
							className="pl-8"
							id={searchId}
							onChange={(event) => setQuery(event.currentTarget.value)}
							onInput={(event) => setQuery(event.currentTarget.value)}
							placeholder="Search by name or path"
							spellCheck={false}
							value={query}
						/>
					</label>
					<div className="grid min-w-0 grid-cols-1 gap-1">
						{filtered.length > 0 ? (
							filtered.length > VIRTUAL_REPOSITORY_THRESHOLD ? (
								<VirtualRecentRepositoryList
									onOpen={(repositoryId) =>
										void setCurrentRepositoryId(repositoryId)
									}
									onRemove={closeRepository}
									repositories={filtered}
								/>
							) : (
								filtered.map((repository) => (
									<RecentRepositoryRow
										key={repository.id}
										onOpen={() => void setCurrentRepositoryId(repository.id)}
										onRemove={(confirmed) =>
											closeRepository(repository.id, confirmed)
										}
										repository={repository}
									/>
								))
							)
						) : (
							<p className="rounded-md border border-dashed px-3 py-4 text-muted-foreground text-sm">
								No repositories match this search.
							</p>
						)}
					</div>
				</>
			)}
		</section>
	);
}
