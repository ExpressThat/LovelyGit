type Listener = (repositoryId: string) => void;
const listeners = new Set<Listener>();

export function subscribeToRepositoryFailures(listener: Listener) {
	listeners.add(listener);
	return () => {
		listeners.delete(listener);
	};
}

export function reportRepositoryFailure(body: unknown) {
	if (!body || typeof body !== "object") return;
	const id =
		"repositoryId" in body
			? body.repositoryId
			: "knownRepositoryId" in body
				? body.knownRepositoryId
				: null;
	if (typeof id !== "string") return;
	for (const listener of listeners) listener(id);
}
