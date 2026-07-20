import { themePaletteSeeds } from "@/generated/theme-palettes";

export type ThemeVariables = {
	accent: string;
	accentForeground: string;
	background: string;
	border: string;
	card: string;
	cardForeground: string;
	foreground: string;
	input: string;
	muted: string;
	mutedForeground: string;
	popover: string;
	popoverForeground: string;
	primary: string;
	primaryForeground: string;
	ring: string;
	secondary: string;
	secondaryForeground: string;
	sidebar: string;
	sidebarAccent: string;
	sidebarAccentForeground: string;
	sidebarBorder: string;
	sidebarForeground: string;
	sidebarPrimary: string;
	sidebarPrimaryForeground: string;
	sidebarRing: string;
};

export function isDarkPalette(value: string) {
	return themePaletteSeeds[findPaletteIndex(value) + 3] === 1;
}

export function resolvePaletteValue(value: string) {
	return themePaletteSeeds[findPaletteIndex(value)] as string;
}

export function createThemeVariables(value: string): ThemeVariables {
	const index = findPaletteIndex(value);
	const baseHue = themePaletteSeeds[index + 1] as number;
	const accentHue = themePaletteSeeds[index + 2] as number;
	const dark = themePaletteSeeds[index + 3];
	return dark
		? createDarkVariables(baseHue, accentHue)
		: createLightVariables(baseHue, accentHue);
}

export function themeColorToHex(value: string) {
	const match = value.match(/oklch\(([\d.]+) ([\d.]+) ([\d.]+)\)/);
	if (!match) return "#778499";
	const lightness = Number(match[1]);
	const chroma = Number(match[2]);
	const hue = (Number(match[3]) * Math.PI) / 180;
	const a = chroma * Math.cos(hue);
	const b = chroma * Math.sin(hue);
	const lab = okLabToLinearSrgb(lightness, a, b).map(linearToSrgb);
	return `#${lab.map(toHexChannel).join("")}`;
}

function findPaletteIndex(value: string) {
	const normalized =
		value === "Dark"
			? "Midnight"
			: value === "Light" || value === "System"
				? "Morning"
				: value;
	for (let index = 0; index < themePaletteSeeds.length; index += 4) {
		if (themePaletteSeeds[index] === normalized) return index;
	}
	return 0;
}

function createLightVariables(
	baseHue: number,
	accentHue: number,
): ThemeVariables {
	return {
		accent: oklch(0.87, 0.04, accentHue),
		accentForeground: oklch(0.22, 0.035, baseHue),
		background: oklch(0.975, 0.012, baseHue),
		border: oklch(0.81, 0.028, baseHue),
		card: oklch(0.94, 0.018, baseHue),
		cardForeground: oklch(0.22, 0.03, baseHue),
		foreground: oklch(0.22, 0.03, baseHue),
		input: oklch(0.81, 0.028, baseHue),
		muted: oklch(0.9, 0.02, baseHue),
		mutedForeground: oklch(0.48, 0.035, baseHue),
		popover: oklch(0.988, 0.01, baseHue),
		popoverForeground: oklch(0.22, 0.03, baseHue),
		primary: oklch(0.48, 0.11, accentHue),
		primaryForeground: oklch(0.99, 0.006, baseHue),
		ring: oklch(0.6, 0.08, accentHue),
		secondary: oklch(0.89, 0.026, baseHue),
		secondaryForeground: oklch(0.25, 0.035, baseHue),
		sidebar: oklch(0.95, 0.016, baseHue),
		sidebarAccent: oklch(0.88, 0.026, baseHue),
		sidebarAccentForeground: oklch(0.22, 0.03, baseHue),
		sidebarBorder: oklch(0.81, 0.028, baseHue),
		sidebarForeground: oklch(0.22, 0.03, baseHue),
		sidebarPrimary: oklch(0.48, 0.11, accentHue),
		sidebarPrimaryForeground: oklch(0.99, 0.006, baseHue),
		sidebarRing: oklch(0.6, 0.08, accentHue),
	};
}

function createDarkVariables(
	baseHue: number,
	accentHue: number,
): ThemeVariables {
	return {
		accent: oklch(0.32, 0.05, accentHue),
		accentForeground: oklch(0.965, 0.014, baseHue),
		background: oklch(0.15, 0.018, baseHue),
		border: "oklch(1 0 0 / 12%)",
		card: oklch(0.215, 0.026, baseHue),
		cardForeground: oklch(0.965, 0.014, baseHue),
		foreground: oklch(0.965, 0.014, baseHue),
		input: "oklch(1 0 0 / 16%)",
		muted: oklch(0.27, 0.03, baseHue),
		mutedForeground: oklch(0.73, 0.04, baseHue),
		popover: oklch(0.195, 0.024, baseHue),
		popoverForeground: oklch(0.965, 0.014, baseHue),
		primary: oklch(0.73, 0.13, accentHue),
		primaryForeground: oklch(0.15, 0.018, baseHue),
		ring: oklch(0.73, 0.13, accentHue),
		secondary: oklch(0.28, 0.034, baseHue),
		secondaryForeground: oklch(0.965, 0.014, baseHue),
		sidebar: oklch(0.205, 0.024, baseHue),
		sidebarAccent: oklch(0.28, 0.034, baseHue),
		sidebarAccentForeground: oklch(0.965, 0.014, baseHue),
		sidebarBorder: "oklch(1 0 0 / 12%)",
		sidebarForeground: oklch(0.965, 0.014, baseHue),
		sidebarPrimary: oklch(0.73, 0.13, accentHue),
		sidebarPrimaryForeground: oklch(0.15, 0.018, baseHue),
		sidebarRing: oklch(0.73, 0.13, accentHue),
	};
}

function oklch(lightness: number, chroma: number, hue: number) {
	return `oklch(${lightness} ${chroma} ${((hue % 360) + 360) % 360})`;
}

function okLabToLinearSrgb(lightness: number, a: number, b: number) {
	const l = lightness + 0.3963377774 * a + 0.2158037573 * b;
	const m = lightness - 0.1055613458 * a - 0.0638541728 * b;
	const s = lightness - 0.0894841775 * a - 1.291485548 * b;
	const [l3, m3, s3] = [l ** 3, m ** 3, s ** 3];
	return [
		4.0767416621 * l3 - 3.3077115913 * m3 + 0.2309699292 * s3,
		-1.2684380046 * l3 + 2.6097574011 * m3 - 0.3413193965 * s3,
		-0.0041960863 * l3 - 0.7034186147 * m3 + 1.707614701 * s3,
	];
}

function linearToSrgb(value: number) {
	const clamped = Math.min(1, Math.max(0, value));
	return clamped <= 0.0031308
		? 12.92 * clamped
		: 1.055 * clamped ** (1 / 2.4) - 0.055;
}

function toHexChannel(value: number) {
	return Math.round(value * 255)
		.toString(16)
		.padStart(2, "0");
}
