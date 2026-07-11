import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, within } from "storybook/test";
import * as icons from "@/components/icons/lovelyIcons";

const entries = Object.entries(icons);

function IconGallery({ labelled }: { labelled: boolean }) {
	return (
		<ul
			className="grid grid-cols-[repeat(auto-fit,minmax(10rem,1fr))] gap-2"
			aria-label="LovelyGit icons"
		>
			{entries.map(([name, Icon]) => (
				<li
					key={name}
					className="flex flex-col items-center gap-2 rounded-lg border bg-card p-3 text-card-foreground"
				>
					<Icon aria-label={labelled ? name : undefined} size={24} />
					<code className="break-all text-xs">{name}</code>
				</li>
			))}
		</ul>
	);
}

const meta = {
	title: "Controls/Icons",
	component: IconGallery,
	parameters: {
		docs: {
			description: {
				component:
					"The shared icon factory renders SVG symbols. Leave decorative icons hidden when the surrounding button carries its own label. Supply an accessible name when the image is meaningful on its own.",
			},
		},
	},
	args: { labelled: true },
} satisfies Meta<typeof IconGallery>;
export default meta;
type Story = StoryObj<typeof meta>;

export const NamedImages: Story = {
	play: async ({ canvas }) => {
		const rows = canvas.getAllByRole("listitem");
		await expect(rows).toHaveLength(entries.length);
		for (const [index, [name]] of entries.entries()) {
			const image = within(rows[index]).getByRole("img", { name });
			await expect(image).toBeVisible();
			await expect(image.querySelector("use")?.getAttribute("href")).toContain(
				"#lovely-",
			);
		}
	},
};

export const Decorative: Story = {
	args: { labelled: false },
	play: async ({ canvas }) => {
		const list = canvas.getByRole("list", { name: "LovelyGit icons" });
		await expect(within(list).queryAllByRole("img")).toHaveLength(0);
		await expect(list.querySelectorAll('svg[aria-hidden="true"]')).toHaveLength(
			entries.length,
		);
	},
};
