// @vitest-environment jsdom

import { afterEach, describe, expect, it, vi } from "vitest";
import { bootstrapApp } from "./bootstrapApp";
import { initSettingsStore } from "./lib/settings/settingsStore";
import { deferred } from "./test/remoteSync";

const calls = vi.hoisted(() => [] as string[]);

vi.mock("./lib/settings/settingsStore", () => ({
	getSetting: vi.fn(() => ""),
	initSettingsStore: vi.fn(async () => {
		calls.push("settings");
	}),
}));

vi.mock("./lib/settings/theme/themeUtils", () => ({
	applyThemeToDocument: vi.fn(() => calls.push("theme")),
	calculateAppearanceSide: vi.fn(() => "light"),
	calculateTheme: vi.fn(() => ({})),
}));

vi.mock("./lib/settings/font/fontUtils", () => ({
	applyFontsToDocument: vi.fn(() => calls.push("fonts")),
}));

vi.mock("react-dom/client", () => ({
	default: {
		createRoot: vi.fn(() => ({
			render: vi.fn(() => {
				calls.push("render");
			}),
		})),
	},
}));

vi.mock("./App", () => ({
	default: () => null,
}));

describe("bootstrapApp", () => {
	afterEach(() => {
		calls.length = 0;
		document.body.replaceChildren();
	});
	it("initializes settings before rendering the app", async () => {
		const pending = deferred<void>();
		vi.mocked(initSettingsStore).mockImplementationOnce(async () => {
			calls.push("settings");
			await pending.promise;
		});

		const root = document.createElement("div");
		document.body.append(root);
		const startup = bootstrapApp(root);
		expect(calls).toEqual(["settings"]);
		expect(root).toBeEmptyDOMElement();
		pending.resolve();
		await startup;

		expect(calls).toEqual(["settings", "theme", "fonts", "render"]);
		expect(
			document.querySelector("#lovely-icon-sprite"),
		).not.toBeInTheDocument();
	});
	it("does not render on a rejected settings initialization and can retry", async () => {
		const root = document.createElement("div");
		vi.mocked(initSettingsStore).mockRejectedValueOnce(
			new Error("Settings unavailable"),
		);
		await expect(bootstrapApp(root)).rejects.toThrow("Settings unavailable");
		expect(calls).toEqual([]);
		expect(root).toBeEmptyDOMElement();
		await bootstrapApp(root);
		expect(calls).toEqual(["settings", "theme", "fonts", "render"]);
	});
});
