export function gitTextForDisplay(text: string) {
	return replaceUnsafeCharacters(text, (codePoint) => {
		return `[U+${formatCodePoint(codePoint)}]`;
	});
}

export function gitTextForAccessibleName(text: string) {
	return replaceUnsafeCharacters(text, (codePoint) => {
		const name = controlName(codePoint) ?? invisibleName(codePoint);
		return name
			? `[${name}, U+${formatCodePoint(codePoint)}]`
			: `[control character, U+${formatCodePoint(codePoint)}]`;
	});
}

export function gitMessageForDisplay(message: string) {
	return replaceUnsafeCharacters(
		message,
		(codePoint) => `[U+${formatCodePoint(codePoint)}]`,
		true,
	);
}

function replaceUnsafeCharacters(
	text: string,
	replacement: (codePoint: number) => string,
	preserveLineBreaks = false,
) {
	let result = "";
	let changed = false;
	for (const character of text) {
		const codePoint = character.codePointAt(0);
		if (preserveLineBreaks && (codePoint === 0x0a || codePoint === 0x0d)) {
			result += character;
			continue;
		}
		if (codePoint !== undefined && isUnsafePathCharacter(codePoint)) {
			result += replacement(codePoint);
			changed = true;
		} else {
			result += character;
		}
	}
	return changed ? result : text;
}

function isUnsafePathCharacter(codePoint: number) {
	return (
		codePoint < 0x20 ||
		(codePoint >= 0x7f && codePoint <= 0x9f) ||
		invisibleName(codePoint) !== undefined
	);
}

function invisibleName(codePoint: number) {
	switch (codePoint) {
		case 0x00ad:
			return "soft hyphen";
		case 0x061c:
			return "Arabic letter mark";
		case 0x200b:
			return "zero width space";
		case 0x200e:
			return "left-to-right mark";
		case 0x200f:
			return "right-to-left mark";
		case 0x202a:
			return "left-to-right embedding";
		case 0x202b:
			return "right-to-left embedding";
		case 0x202c:
			return "pop directional formatting";
		case 0x202d:
			return "left-to-right override";
		case 0x202e:
			return "right-to-left override";
		case 0x2060:
			return "word joiner";
		case 0x2066:
			return "left-to-right isolate";
		case 0x2067:
			return "right-to-left isolate";
		case 0x2068:
			return "first strong isolate";
		case 0x2069:
			return "pop directional isolate";
		case 0xfeff:
			return "zero width no-break space";
		default:
			return undefined;
	}
}

function controlName(codePoint: number) {
	switch (codePoint) {
		case 0x09:
			return "tab";
		case 0x0a:
			return "line feed";
		case 0x0d:
			return "carriage return";
		default:
			return undefined;
	}
}

function formatCodePoint(codePoint: number) {
	return codePoint.toString(16).toUpperCase().padStart(4, "0");
}
