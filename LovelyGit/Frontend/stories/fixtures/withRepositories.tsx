import type { Decorator } from "@storybook/react-vite";
import {
	RepositoryProvider,
	useRepositoryContext,
} from "@/lib/repositoryContext";

function Selection() {
	const { currentRepository, isLoadingRepositories } = useRepositoryContext();
	return (
		<output className="mt-4 block text-sm" aria-label="Selected repository">
			{isLoadingRepositories
				? "Loading…"
				: (currentRepository?.path ?? "None selected")}
		</output>
	);
}

export const withRepositories: Decorator = (Story) => (
	<RepositoryProvider>
		<Story />
		<Selection />
	</RepositoryProvider>
);
