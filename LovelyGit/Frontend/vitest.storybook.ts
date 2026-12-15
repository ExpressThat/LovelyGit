import path from "node:path";
import { storybookTest } from "@storybook/addon-vitest/vitest-plugin";
import tailwindcss from "@tailwindcss/vite";
import { playwright } from "@vitest/browser-playwright";
import { defineConfig } from "vitest/config";

const channel = process.env.STORYBOOK_BROWSER_CHANNEL;

export default defineConfig({
	test: {
		projects: [
			{
				extends: true,
				optimizeDeps: {
					include: [
						"@base-ui/react/alert-dialog",
						"@base-ui/react/menu",
						"@base-ui/react/preview-card",
						"react-dom",
					],
				},
				plugins: [
					tailwindcss(),
					storybookTest({
						configDir: path.join(import.meta.dirname, ".storybook"),
					}),
				],
				test: {
					name: "storybook",
					browser: {
						enabled: true,
						headless: true,
						provider: playwright({ launchOptions: { channel } }),
						instances: [{ browser: "chromium" }],
					},
				},
			},
		],
	},
});
