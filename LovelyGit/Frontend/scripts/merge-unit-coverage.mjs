import v8 from "@vitest/coverage-v8";

function executed({ s, f, b }) {
	return (
		Object.values(s).some(Boolean) ||
		Object.values(f).some(Boolean) ||
		Object.values(b).some((counts) => counts.some(Boolean))
	);
}

// V8 also maps sources that a shard never imported. Those zero-hit maps can
// describe different generated functions from the loaded jsdom module.
// Keep every executed map, or one untouched map if no shard ran the file.
export function reconcileCoverage(maps) {
	const untouched = new Map();
	const loaded = new Set();
	const results = [];
	for (const map of maps) {
		if (!map || !Object.keys(map).length)
			throw new Error("Missing shard coverage");
		const hits = {};
		for (const [path, file] of Object.entries(map)) {
			if (executed(file)) {
				loaded.add(path);
				untouched.delete(path);
				hits[path] = file;
			} else if (!loaded.has(path)) {
				untouched.set(path, file);
			}
		}
		results.push(hits);
	}
	return [...results, Object.fromEntries(untouched)];
}

export default {
	...v8,
	async getProvider() {
		const provider = await v8.getProvider();
		const merge = provider.mergeReports.bind(provider);
		provider.mergeReports = (maps) => merge(reconcileCoverage(maps));
		return provider;
	},
};
