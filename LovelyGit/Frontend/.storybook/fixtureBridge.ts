export async function requestNativeMessage(command: string) {
	throw new Error(`No desktop fixture for ${command}.`);
}

export function subscribeNativeMessage() {
	return () => {};
}
