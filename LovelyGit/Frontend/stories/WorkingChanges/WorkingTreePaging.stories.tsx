import type { Meta, StoryObj } from "@storybook/react-vite";
import type { ComponentProps } from "react";
import { expect, within } from "storybook/test";
import { useWorkingTreeChanges } from "@/components/WorkingChanges/useWorkingTreeChanges";
import { WorkingChangesList } from "@/components/WorkingChanges/WorkingChangesList";
import { WorkingChangesPanel } from "@/components/WorkingChanges/WorkingChangesPanel";
import { expirePage } from "../../.storybook/workingTreeFixture";
import { expectFocused, expectPointerTarget } from "../checks";
import { workingPanel } from "../fixtures/workingPanel";

function PagedPanel(args: ComponentProps<typeof WorkingChangesPanel>) {
	const tree = useWorkingTreeChanges(args.repositoryId, true);
	return (
		<div className="h-[820px] max-h-[85vh] max-w-xl">
			<WorkingChangesPanel
				{...args}
				changes={tree.changes}
				totalCount={tree.totalCount}
				error={tree.status === "error" ? tree.message : null}
				isLoading={tree.status === "loading" || tree.isReloading}
				onRefresh={tree.reload}
				paging={tree.paging}
			/>
		</div>
	);
}

const meta = {
	title: "Working changes/Working tree paging",
	component: WorkingChangesPanel,
	subcomponents: { WorkingChangesList },
	parameters: {
		docs: {
			description: {
				component:
					"Review large changes in groups of 250. Tab to the page controls and use Enter or Space. The live range and visible paths refer to the same snapshot. Discard page reviews only this page’s eligible files. Stage all applies to the entire checkout. If a page belongs to a different snapshot, the previous list stays visible. Retry the page or refresh to return to the first page.",
			},
		},
	},
	args: workingPanel(),
	render: (args) => <PagedPanel {...args} />,
} satisfies Meta<typeof WorkingChangesPanel>;
export default meta;
type Story = StoryObj<typeof meta>;

export const BrowseAndRefresh: Story = {
	play: async ({ canvas, userEvent }) => {
		const nav = within(
			await canvas.findByRole("navigation", { name: "Unstaged files pages" }),
		);
		await expect(nav.getByRole("status")).toHaveTextContent("1–250 of 1001");
		await expect(
			nav.getByRole("button", { name: "First file page" }),
		).toBeDisabled();
		await expect(
			canvas.getByRole("button", { name: "Discard page" }),
		).toBeEnabled();
		const next = nav.getByRole("button", { name: "Next file page" });
		await expectPointerTarget(next);
		await userEvent.click(next);
		await canvas.findByText("note-0251.txt");
		await expectFocused(next);
		await userEvent.keyboard("{Enter}");
		await canvas.findByText("note-0501.txt");
		await expect(nav.getByRole("status")).toHaveTextContent("501–750 of 1001");
		await userEvent.click(nav.getByRole("button", { name: "Last file page" }));
		await canvas.findByText("note-1001.txt");
		await expect(next).toBeDisabled();
		await userEvent.click(
			canvas.getByRole("button", { name: "Refresh working changes" }),
		);
		await canvas.findByText("note-0001.txt");
		await expect(nav.getByRole("status")).toHaveTextContent("1–250 of 1001");
	},
};

export const ExpiredPage: Story = {
	beforeEach: expirePage,
	play: async ({ canvas, userEvent }) => {
		const next = await canvas.findByRole("button", { name: "Next file page" });
		await userEvent.click(next);
		await expect(await canvas.findByRole("alert")).toHaveTextContent(
			/snapshot/,
		);
		await expect(canvas.getByText("note-0001.txt")).toBeVisible();
		await expectFocused(next);
		await userEvent.keyboard(" ");
		await canvas.findByText("note-0251.txt");
		await expect(canvas.queryByRole("alert")).toBeNull();
	},
};
