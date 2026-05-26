import { useState } from "react";
import catalog from "../.storybook/catalog.json";

export function ComponentReference() {
	const [query, setQuery] = useState("");
	const [area, setArea] = useState("");
	const [pending, setPending] = useState(false);
	const matches = catalog.filter(
		(entry) =>
			(!area || area === entry.group) &&
			(!pending || entry.stories.length === 0) &&
			[entry.name, entry.source, ...entry.props.map((prop) => prop.name)]
				.join(" ")
				.toLowerCase()
				.includes(query.trim().toLowerCase()),
	);

	return (
		<div>
			<div
				style={{
					display: "flex",
					gap: "1rem",
					flexWrap: "wrap",
					alignItems: "center",
				}}
			>
				<label>
					Search by component, path or prop{" "}
					<input
						type="search"
						value={query}
						onChange={(event) => setQuery(event.target.value)}
					/>
				</label>
				<label>
					Area{" "}
					<select
						value={area}
						onChange={(event) => setArea(event.target.value)}
					>
						<option value="">All areas</option>
						{[...new Set(catalog.map((entry) => entry.group))].map((group) => (
							<option key={group} value={group}>
								{group}
							</option>
						))}
					</select>
				</label>
				<label>
					<input
						type="checkbox"
						checked={pending}
						onChange={(event) => setPending(event.target.checked)}
					/>{" "}
					Missing direct stories
				</label>
			</div>
			<p role="status">
				{matches.length} of {catalog.length} component exports
			</p>
			{matches.map((entry) => (
				<ReferenceEntry key={entry.source + entry.name} entry={entry} />
			))}
		</div>
	);
}

export function SourceReference({ source }: { source: string }) {
	const entries = catalog.filter((entry) => entry.source === source);
	return (
		<div>
			<p>
				<code>{source}</code>
			</p>
			{entries.map((entry) => (
				<ReferenceEntry key={entry.name} entry={entry} />
			))}
		</div>
	);
}

function ReferenceEntry({ entry }: { entry: (typeof catalog)[number] }) {
	const [open, setOpen] = useState(false);
	return (
		<details
			onToggle={(event) => setOpen(event.currentTarget.open)}
			style={{ paddingBlock: "0.45rem", overflowWrap: "anywhere" }}
		>
			<summary style={{ cursor: "pointer" }}>
				<strong>{entry.name}</strong> · {entry.group}
				{entry.stories.length > 0 ? " · Stories available" : ""}
			</summary>
			{open && (
				<>
					{entry.description && <p>{entry.description}</p>}
					<p>
						Defined in{" "}
						<code>
							{entry.definition}#{entry.line}
						</code>
					</p>
					<pre>
						<code>{`import ${entry.exported === "default" ? entry.name : `{ ${entry.name} }`} from "${entry.source.replace(/^src\//, "@/").replace(/\.tsx?$/, "")}";`}</code>
					</pre>
					{entry.props.length > 0 && (
						<table>
							<caption>{entry.name} props</caption>
							<thead>
								<tr>
									<th>Prop</th>
									<th>Required</th>
									<th>Type</th>
								</tr>
							</thead>
							<tbody>
								{entry.props.map((prop) => (
									<tr key={prop.name}>
										<td>{prop.name}</td>
										<td>{prop.optional ? "No" : "Yes"}</td>
										<td>
											<code>{prop.type}</code>
										</td>
									</tr>
								))}
							</tbody>
						</table>
					)}
					{entry.usedBy.length > 0 && (
						<p>Rendered in {entry.usedBy.join(", ")}</p>
					)}
					{entry.stories.length > 0 && (
						<p>Examples in {entry.stories.join(", ")}</p>
					)}
				</>
			)}
		</details>
	);
}
