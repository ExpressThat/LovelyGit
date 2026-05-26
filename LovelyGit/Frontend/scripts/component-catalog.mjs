import { writeFileSync } from "node:fs";
import path from "node:path";
import ts from "typescript";

const config = ts.readConfigFile("tsconfig.app.json", ts.sys.readFile);
const { fileNames, options } = ts.parseJsonConfigFileContent(
	config.config,
	ts.sys,
	process.cwd(),
);
const stories = ts.sys.readDirectory("stories", [".tsx"], undefined, [
	"**/*.stories.tsx",
]);
const program = ts.createProgram([...fileNames, ...stories], options);
const checker = program.getTypeChecker();
const references = new Map();
const documented = new Map();
const components = [];
const sources = program.getSourceFiles().filter((file) => {
	const name = relative(file);
	return (
		!file.isDeclarationFile &&
		name.startsWith("src/") &&
		!name.startsWith("src/test/") &&
		!/\.test\./.test(name)
	);
});

function relative(file) {
	return path.relative(process.cwd(), file.fileName).replaceAll("\\", "/");
}

function target(symbol) {
	return symbol?.flags & ts.SymbolFlags.Alias
		? checker.getAliasedSymbol(symbol)
		: symbol;
}

function record(map, symbol, file) {
	if (!symbol) return;
	if (!map.has(symbol)) map.set(symbol, new Set());
	map.get(symbol).add(relative(file));
}

function scan(node, file, isStory) {
	if (
		isStory &&
		ts.isPropertyAssignment(node) &&
		node.name.getText() === "component"
	) {
		record(
			documented,
			target(checker.getSymbolAtLocation(node.initializer)),
			file,
		);
	}
	if (
		!isStory &&
		(ts.isJsxOpeningElement(node) || ts.isJsxSelfClosingElement(node))
	) {
		record(references, target(checker.getSymbolAtLocation(node.tagName)), file);
	}
	ts.forEachChild(node, (child) => scan(child, file, isStory));
}

function propsFor(signature, file) {
	const parameter = signature.parameters[0];
	if (!parameter) return [];
	const type = checker.getTypeOfSymbolAtLocation(parameter, file);
	const entries = new Map();
	for (const variant of type.isUnion() ? type.types : [type]) {
		for (const prop of variant.getProperties()) {
			const name = prop.getName();
			const declaration = prop.valueDeclaration ?? prop.declarations?.[0];
			if (!declaration || name === "key" || name === "ref") continue;
			if (relative(declaration.getSourceFile()).includes("@types/react/"))
				continue;
			const value = checker.getTypeOfSymbolAtLocation(prop, declaration);
			const types = entries.get(name) ?? {
				name,
				optional: false,
				values: new Set(),
			};
			types.optional ||=
				Boolean(prop.flags & ts.SymbolFlags.Optional) ||
				(type.isUnion() && !type.getProperty(name));
			types.values.add(checker.typeToString(value, declaration));
			entries.set(name, types);
		}
	}
	return Array.from(entries.values(), ({ name, optional, values }) => ({
		name,
		optional,
		type: Array.from(values).join(" | "),
	}));
}

for (const file of sources) scan(file, file, false);
for (const name of stories) {
	const file = program.getSourceFile(name);
	if (file) scan(file, file, true);
}
for (const file of sources) {
	const source = relative(file);
	const module = checker.getSymbolAtLocation(file);
	if (!module) continue;
	for (const entry of checker.getExportsOfModule(module)) {
		const symbol = target(entry);
		const name =
			entry.name === "default"
				? symbol.valueDeclaration?.name?.text
				: entry.name;
		if (!name || !/^[A-Z]/.test(name) || !symbol.valueDeclaration) continue;
		const type = checker.getTypeOfSymbolAtLocation(symbol, file);
		const signature = type.getCallSignatures()[0];
		if (!signature) continue;
		const result = checker.typeToString(signature.getReturnType(), file);
		if (!/\b(Element|ReactNode|ReactElement|ReactPortal)\b/.test(result))
			continue;
		if (!relative(symbol.valueDeclaration.getSourceFile()).startsWith("src/"))
			continue;
		const group =
			source.startsWith("src/components/") && source.split("/").length > 3
				? source.split("/")[2]
				: "Workspace";
		const location = symbol.valueDeclaration.getStart();
		const declaration = symbol.valueDeclaration.getSourceFile();
		components.push({
			name,
			group,
			source,
			exported: entry.name,
			line: declaration.getLineAndCharacterOfPosition(location).line + 1,
			definition: relative(declaration),
			description: ts.displayPartsToString(
				symbol.getDocumentationComment(checker),
			),
			props: propsFor(signature, file),
			usedBy: [...(references.get(symbol) ?? [])].sort(),
			stories: [...(documented.get(symbol) ?? [])].sort(),
		});
	}
}
components.sort(
	(a, b) => a.group.localeCompare(b.group) || a.name.localeCompare(b.name),
);
if (!components.length) throw new Error("No component exports were found.");
writeFileSync(".storybook/catalog.json", JSON.stringify(components));
const documentedCount = components.filter(
	(entry) => entry.stories.length,
).length;
console.log(
	`Component exports: ${components.length}. Direct Storybook metadata: ${documentedCount}.`,
);
