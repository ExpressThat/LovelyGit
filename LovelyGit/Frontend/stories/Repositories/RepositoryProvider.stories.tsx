import type { Meta, StoryObj } from "@storybook/react-vite";
import { useState } from "react";
import { expect, waitFor } from "storybook/test";
import { NewTab } from "@/components/NewTab/NewTab";
import { RepositoryUnavailable } from "@/components/RepositoryUnavailable";
import {
	editCommitDraft,
	forgetCommitDraft,
	getCommitDraft,
} from "@/lib/commitDrafts";
import {
	RepositoryProvider,
	useRepositoryContext,
} from "@/lib/repositoryContext";
import { sampleRepository } from "../../.storybook/fixtureBridge";
import { expectFullyVisible } from "../checks";

function Recovery() {
	const { currentRepository, isLoadingRepositories } = useRepositoryContext();
	const [online, setOnline] = useState(false);
	if (isLoadingRepositories) return <p role="status">Loading repositories…</p>;
	if (!currentRepository) return <NewTab />;
	if (online) return <p role="status">Reopened {currentRepository.path}</p>;
	return (
		<RepositoryUnavailable
			error="Drive offline"
			checking={false}
			retry={() => setOnline(true)}
		/>
	);
}

const meta = {
	title: "Repositories/RepositoryProvider",
	component: RepositoryProvider,
	parameters: {
		docs: {
			description: {
				component:
					"Owns the saved repository list and current selection. Opening a different folder leaves offline entries available. Locating the same repository updates its path in place. Explicitly discarding the draft and removing a tab clears its in-memory commit draft after the saved path is removed. Files on disk stay in place. These examples simulate an offline drive in memory.",
			},
		},
	},
	args: { children: null },
	render: () => (
		<RepositoryProvider>
			<Recovery />
		</RepositoryProvider>
	),
} satisfies Meta<typeof RepositoryProvider>;
export default meta;
type Story = StoryObj<typeof meta>;

export const ReconnectMovedFolder: Story = {
	play: async ({ canvas, userEvent }) => {
		await userEvent.click(
			await canvas.findByRole("button", { name: "Locate folder" }),
		);
		const field = canvas.getByRole("textbox", {
			name: "New repository folder",
		});
		await expect(field).toHaveFocus();
		await userEvent.type(field, "Z:/Moved/Harbor{Enter}");
		await expect(await canvas.findByRole("status")).toHaveTextContent(
			"Reopened Z:/Moved/Harbor",
		);
		await expect(canvas.queryByText("Z:/Work/Harbor")).not.toBeInTheDocument();
	},
};

export const ChooseAnother: Story = {
	play: async ({ canvas, userEvent }) => {
		const button = await canvas.findByRole("button", {
			name: "Open another repository",
		});
		await expect(canvas.getByRole("alert")).toHaveTextContent("Drive offline");
		button.focus();
		await userEvent.keyboard("{Enter}");
		await expect(
			await canvas.findByRole("heading", { name: "Open a repository" }),
		).toBeVisible();
		const entry = canvas.getByRole("button", { name: /Harbor/ });
		await expect(entry).toHaveTextContent("Z:/Work/Harbor");
		await userEvent.click(entry);
		await userEvent.click(
			await canvas.findByRole("button", { name: "Try again" }),
		);
		await expect(await canvas.findByRole("status")).toHaveTextContent(
			"Reopened Z:/Work/Harbor",
		);
	},
};
export const ForgetEntry: Story = {
	beforeEach: () => {
		editCommitDraft(sampleRepository.id, {
			title: "Check tide marks",
			body: "",
		});
		return () => forgetCommitDraft(sampleRepository.id);
	},
	globals: { theme: "Midnight" },
	play: async ({ canvas, userEvent }) => {
		const remove = await canvas.findByRole("button", { name: "Remove entry" });
		await expectFullyVisible(remove);
		await userEvent.click(remove);
		await expect(canvas.getByRole("status")).toHaveTextContent(
			"All files on disk",
		);
		await expect(canvas.getByRole("status")).toHaveTextContent("unsent commit");
		await userEvent.click(canvas.getByRole("button", { name: "Cancel" }));
		await expect(getCommitDraft(sampleRepository.id).normal.title).toBe(
			"Check tide marks",
		);
		await expect(canvas.getByText("Z:/Work/Harbor")).toBeVisible();
		const restored = canvas.getByRole("button", { name: "Remove entry" });
		await expect(restored).toHaveFocus();
		await userEvent.click(restored);
		await userEvent.click(
			canvas.getByRole("button", { name: "Discard draft and remove" }),
		);
		await waitFor(() =>
			expect(
				canvas.getByRole("heading", { name: "Open a repository" }),
			).toBeVisible(),
		);
		await expect(
			canvas.queryByRole("button", { name: /Harbor/ }),
		).not.toBeInTheDocument();
		await expect(getCommitDraft(sampleRepository.id).normal.title).toBe("");
		await expect(
			canvas.queryByRole("region", { name: "Recent repositories" }),
		).not.toBeInTheDocument();
	},
};
