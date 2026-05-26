import {
	existsSync,
	mkdirSync,
	readdirSync,
	readFileSync,
	writeFileSync,
} from "node:fs";
import path from "node:path";
import { pathToFileURL } from "node:url";
import ts from "typescript";

export function referencePath(source) {
	return source
		.replace(/^src\//, "stories/reference/")
		.replace(/\.tsx$/, ".mdx");
}

export function referencePage(source, code) {
	if (
		!/^src\/.+\.tsx$/.test(source) ||
		/\.test\.tsx$|^src\/test\//.test(source)
	)
		return null;
	const file = ts.createSourceFile(
		source,
		code,
		ts.ScriptTarget.Latest,
		true,
		ts.ScriptKind.TSX,
	);
	const controls = new Set();
	const roles = new Set();
	const events = new Set();
	const attributes = new Set();
	const exported = new Set();
	const componentName = /^[A-Z]/;
	function visit(node) {
		if (ts.isJsxOpeningElement(node) || ts.isJsxSelfClosingElement(node)) {
			const name = node.tagName.getText(file);
			if (
				/^(button|textarea|input|a|select|summary)$/.test(name) ||
				componentName.test(name)
			) {
				controls.add(name);
			}
		}
		if (ts.isJsxAttribute(node)) {
			const name = node.name.getText(file);
			if (
				name === "role" &&
				node.initializer &&
				ts.isStringLiteral(node.initializer)
			) {
				roles.add(node.initializer.text);
			}
			if (/^aria-|^tabIndex$|^htmlFor$/.test(name)) attributes.add(name);
			if (/^on[A-Z]/.test(name)) events.add(name);
		}
		ts.forEachChild(node, visit);
	}

	for (const statement of file.statements) {
		if (
			ts.isExportDeclaration(statement) &&
			statement.exportClause &&
			ts.isNamedExports(statement.exportClause) &&
			!statement.isTypeOnly
		) {
			for (const item of statement.exportClause.elements) {
				if (!item.isTypeOnly && componentName.test(item.name.text))
					exported.add(item.name.text);
			}
		}
		if (
			ts.isExportAssignment(statement) &&
			ts.isIdentifier(statement.expression)
		) {
			exported.add(statement.expression.text);
		}
		if (
			!statement.modifiers?.some(
				(modifier) => modifier.kind === ts.SyntaxKind.ExportKeyword,
			)
		)
			continue;
		if (
			ts.isFunctionDeclaration(statement) &&
			statement.name &&
			componentName.test(statement.name.text)
		) {
			exported.add(statement.name.text);
		}
		if (ts.isVariableStatement(statement)) {
			for (const declaration of statement.declarationList.declarations) {
				if (
					ts.isIdentifier(declaration.name) &&
					/^[A-Z].*[a-z]/.test(declaration.name.text)
				) {
					exported.add(declaration.name.text);
				}
			}
		}
	}
	if (exported.size === 0) return null;
	visit(file);
	const name = source.replace(/^src\//, "").replace(/\.tsx$/, "");
	const label = path.basename(name);
	const links = path.posix.relative(
		path.posix.dirname(referencePath(source)),
		"stories/ComponentReference",
	);
	const sections = [
		["Composes", controls],
		["Explicit roles", roles],
		["Accessibility attributes", attributes],
		["Event bindings", events],
	];
	const notes = sections
		.filter(([, values]) => values.size)
		.map(
			([title, values]) =>
				"**" +
				title +
				"**  " +
				[...values]
					.sort()
					.map((value) => `\`${value}\``)
					.join(", "),
		)
		.join("\n\n");
	return [
		'import { Meta, Source } from "@storybook/addon-docs/blocks";',
		`import { SourceReference } from "${links.startsWith(".") ? links : `./${links}`}";`,
		`import code from "@/${name}.tsx?raw";`,
		"",
		`<Meta title="Source/${name.replace(/^components\//, "")}" />`,
		"",
		`# ${label}`,
		"",
		`<SourceReference source="${source}" />`,
		"",
		notes,
		"",
		"## Implementation",
		"",
		'<Source code={code} language="tsx" />',
		"",
	].join("\n");
}

function sync() {
	const files = readdirSync("src", { recursive: true });
	const expected = new Set();
	const check = process.argv.includes("--check");
	const differences = [];
	for (const file of files) {
		if (!file.endsWith(".tsx")) continue;
		const source = `src/${file.replaceAll("\\", "/")}`;
		const page = referencePage(source, readFileSync(source, "utf8"));
		if (!page) continue;
		const target = referencePath(source);
		expected.add(target);
		if (
			existsSync(target) &&
			readFileSync(target, "utf8").replaceAll("\r\n", "\n") === page
		)
			continue;
		if (check) differences.push(target);
		else {
			mkdirSync(path.dirname(target), { recursive: true });
			writeFileSync(target, page);
		}
	}
	if (existsSync("stories/reference")) {
		for (const file of readdirSync("stories/reference", { recursive: true })) {
			const name = `stories/reference/${file.replaceAll("\\", "/")}`;
			if (name.endsWith(".mdx") && !expected.has(name)) differences.push(name);
		}
	}
	if (differences.length)
		throw new Error(
			`Update or remove outdated reference pages: ${differences.join(", ")}`,
		);
	console.log(`Component reference pages: ${expected.size}`);
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href)
	sync();
