import type { Preview } from "@storybook/react-vite";
import { domMax, LazyMotion } from "motion/react";
import { type ReactNode, useLayoutEffect } from "react";
import "@/App.css";
import "./preview.css";

function Theme({ name, children }: { name: string; children: ReactNode }) {
	useLayoutEffect(() => {
		const root = document.documentElement;
		root.dataset.theme = name;
		root.classList.toggle("dark", name === "Midnight");
	}, [name]);
	return (
		<LazyMotion features={domMax} strict>
			{children}
		</LazyMotion>
	);
}

export default {
	tags: ["autodocs"],
	globalTypes: {
		theme: {
			description: "LovelyGit appearance",
			toolbar: {
				icon: "paintbrush",
				items: ["Morning", "Midnight"],
				dynamicTitle: true,
			},
		},
	},
	initialGlobals: { theme: "Morning" },
	parameters: {
		a11y: { test: "error" },
		backgrounds: { disable: true },
		layout: "padded",
	},
	decorators: [
		(Story, { globals }) => (
			<Theme name={globals.theme}>
				<Story />
			</Theme>
		),
	],
} satisfies Preview;
