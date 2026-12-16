// The native bridge owns the timeout. Keep only unsettled reads here so
// eviction of a completed snapshot never cancels a live viewer's request.
export class PendingCommitReads<T> {
	private readonly pending = new Map<string, Promise<T>>();

	read(key: string, request: () => Promise<T>, publish: (value: T) => void) {
		const current = this.pending.get(key);
		if (current) return current;

		const read: Promise<T> = request().then(
			(value) => {
				if (this.pending.get(key) !== read) {
					throw new Error(
						"The repository changed. Retry to reload this commit.",
					);
				}
				this.pending.delete(key);
				publish(value);
				return value;
			},
			(error: unknown) => {
				if (this.pending.get(key) === read) this.pending.delete(key);
				throw error;
			},
		);
		this.pending.set(key, read);
		return read;
	}

	invalidate(repositoryId: string) {
		const prefix = `${repositoryId}\0`;
		for (const key of this.pending.keys()) {
			if (key.startsWith(prefix)) this.pending.delete(key);
		}
	}

	clear() {
		this.pending.clear();
	}
}
