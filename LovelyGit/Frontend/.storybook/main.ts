import { fileURLToPath } from "node:url";
import type { StorybookConfig } from "@storybook/react-vite";

export default {
	stories: ["../stories/**/*.mdx", "../stories/**/*.stories.tsx"],
	framework: "@storybook/react-vite",
	addons: [
		"@storybook/addon-docs",
		"@storybook/addon-a11y",
		"@storybook/addon-vitest",
	],
	core: { disableTelemetry: true },
	viteFinal(config) {
		// The desktop Vite build owns ../wwwroot. Storybook must never clean it.
		config.build = { ...config.build, emptyOutDir: false };
		config.resolve ??= {};
		const original = config.resolve.alias ?? [];
		config.resolve.alias = [
			{
				find: "@/lib/nativeMessaging",
				replacement: fileURLToPath(
					new URL("./fixtureBridge.ts", import.meta.url),
				),
			},
			{
				find: "@",
				replacement: fileURLToPath(new URL("../src", import.meta.url)),
			},
			...(Array.isArray(original)
				? original
				: Object.entries(original).map(([find, replacement]) => ({
						find,
						replacement,
					}))),
		];
		return config;
	},
} satisfies StorybookConfig;
