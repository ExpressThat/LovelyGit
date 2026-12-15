import type { PaletteItem } from "./commandPaletteItems";

// Palette items are replaced when their underlying repository changes.
// Index text on the first search and release it with its item.
const text = new WeakMap<PaletteItem, string>();

function normalize(value: string) {
	return value.normalize().toLocaleLowerCase().replaceAll("\\", "/");
}

function searchable(item: PaletteItem) {
	let value = text.get(item);
	if (value === undefined) {
		const name = item.repositoryName ?? item.label;
		value = normalize(`${name}\n${item.description}`);
		text.set(item, value);
	}
	return value;
}

export function repositoryMode(query: string) {
	return query.trimStart().startsWith("@");
}

export function filterPaletteItems(items: PaletteItem[], query: string) {
	const scoped = repositoryMode(query);
	const value = normalize(scoped ? query.trimStart().slice(1) : query).trim();
	if (!value) {
		return scoped
			? items.filter((item) => item.repositoryName !== undefined)
			: items;
	}
	const terms = value.split(/\s+/);
	if (!scoped) {
		return items.filter((item) => {
			const match = searchable(item);
			return terms.every(
				(term) => match.includes(term) || item.keywords.includes(term),
			);
		});
	}

	// Preserve tab order for ties without sorting the entire saved list.
	const exactName = `${value}\n`;
	const exact: PaletteItem[] = [];
	const prefix: PaletteItem[] = [];
	const other: PaletteItem[] = [];
	for (const item of items) {
		if (item.repositoryName === undefined) continue;
		const match = searchable(item);
		if (!terms.every((term) => match.includes(term))) continue;
		if (match.startsWith(exactName)) exact.push(item);
		else if (match.startsWith(value)) prefix.push(item);
		else other.push(item);
	}
	return exact.concat(prefix, other);
}
