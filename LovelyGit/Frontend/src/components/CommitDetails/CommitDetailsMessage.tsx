export function CommitDetailsMessage({ message }: { message: string }) {
	if (!message) return null;

	return (
		<pre className="custom-scrollbar max-h-36 overflow-x-hidden overflow-y-auto whitespace-pre-wrap break-words rounded-md border bg-card p-3 font-mono text-xs leading-5 text-card-foreground [overflow-wrap:anywhere] min-[1000px]:max-h-56">
			{message}
		</pre>
	);
}
