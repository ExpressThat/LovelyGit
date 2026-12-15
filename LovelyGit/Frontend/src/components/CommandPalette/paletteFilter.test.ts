import { expect, it, vi } from "vitest";
import { Search } from "@/components/icons/lovelyIcons";
import { filterPaletteItems, type PaletteItem } from "./commandPaletteItems";

const items: PaletteItem[] = Array.from({ length: 1000 }, (_, i) => ({
	id: `repo:${i}`,
	label: `Switch to Project ${i}`,
	description: `C:/Projects/Workspace/Project-${i}`,
	keywords: "switch to repository tab open",
	repositoryName: `Project ${i}`,
	icon: Search,
	run: vi.fn(),
}));

it("keeps typed search terms scoped to the same entry across a thousand repositories", () => {
	const queries = [
		"w",
		"wo",
		"work",
		"workspace",
		"workspace/",
		"workspace/project",
		"workspace/project-",
		"workspace/project-9",
		"workspace/project-99",
		"workspace/project-999",
	];
	expect(
		queries.map((query) => filterPaletteItems(items, query).length),
	).toEqual([1000, 1000, 1000, 1000, 1000, 1000, 1000, 111, 11, 1]);
	expect(filterPaletteItems(items, "@workspace\\project-999")).toEqual([
		items[999],
	]);
	expect(filterPaletteItems(items, "@project 999")).toEqual([items[999]]);
	expect(filterPaletteItems(items, "@switch")).toEqual([]);
	expect(filterPaletteItems(items, "@repository")).toEqual([]);
	expect(filterPaletteItems(items, "switch to workspace/Project-999")).toEqual([
		items[999],
	]);
});

it("ranks names ahead of path-only matches and retains tab order for ties", () => {
	const row = (name: string, path: string) => ({
		...items[0],
		description: path,
		repositoryName: name,
	});
	const projects = [
		row("Manual", "C:/Café/Manual"),
		row("Café tools", "C:/tools"),
		row("Café", "C:/Work"),
		row("Cafe\u0301", "C:/Archive"),
		row("@home", "C:/docs"),
	];
	expect(filterPaletteItems(projects, "@ cafe\u0301")).toEqual([
		projects[2],
		projects[3],
		projects[1],
		projects[0],
	]);
	expect(filterPaletteItems(projects, "@@home")).toEqual([projects[4]]);
	expect(filterPaletteItems(projects, "@")).toEqual(projects);
	expect(filterPaletteItems(projects, "  ")).toBe(projects);
	expect(filterPaletteItems(projects, "@home archive")).toEqual([]);
});
