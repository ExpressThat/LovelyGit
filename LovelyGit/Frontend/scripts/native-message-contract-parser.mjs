export function parseContracts(content) {
	const pattern =
		/\[NativeMessageContract\s*\((?<args>[^\]]*)\)\s*\]\s*(?<messageType>[A-Za-z_][A-Za-z0-9_]*)/g;

	return [...content.matchAll(pattern)].map((match) => {
		const contract = parseContractArgs(match.groups.args);
		if (!contract.requestType && !contract.responseType) {
			throw new Error(
				`NativeMessageContract for '${match.groups.messageType}' must specify a request type, response type, or both.`,
			);
		}

		return {
			messageType: match.groups.messageType.trim(),
			...contract,
		};
	});
}

function parseContractArgs(args) {
	const namedRequest = args.match(
		/RequestType\s*=\s*typeof\s*\(\s*(?<type>[^)]+?)\s*\)/,
	);
	const namedResponse = args.match(
		/ResponseType\s*=\s*typeof\s*\(\s*(?<type>[^)]+?)\s*\)/,
	);

	if (namedRequest || namedResponse) {
		return {
			requestType: namedRequest?.groups.type.trim() ?? null,
			responseType: namedResponse?.groups.type.trim() ?? null,
		};
	}

	const typeMatches = [...args.matchAll(/typeof\s*\(\s*(?<type>[^)]+?)\s*\)/g)];
	return {
		requestType: typeMatches[0]?.groups.type.trim() ?? null,
		responseType: typeMatches[1]?.groups.type.trim() ?? null,
	};
}
