import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor } from "storybook/test";
import { RepositoryUnavailable } from "@/components/RepositoryUnavailable";
import { clearRemoteSyncStatusCache } from "@/components/TopNavBar/components/remoteSyncStatusCache";
import { syncActionLabel } from "@/components/TopNavBar/components/SyncCountBadge";
import { useRemoteSyncStatus } from "@/components/TopNavBar/components/useRemoteSyncStatus";
import { RepositoryProvider } from "@/lib/repositoryContext";

import { useRepositoryAvailability } from "@/useRepositoryAvailability";
import {
	sampleRepository,
	setDriveConnected,
} from "../../.storybook/fixtureBridge";

import { expectFullyVisible } from "../checks";

const meta = {
	title: "Repositories/RepositoryUnavailable",
	component: RepositoryUnavailable,
	decorators: [
		(Story) => (
			<RepositoryProvider>
				<Story />
			</RepositoryProvider>
		),
	],
	args: {
		checking: false,
		error: "The drive containing this repository is offline.",
		retry: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"Retry a disconnected drive or locate a moved repository while keeping the original tab. Escape cancels the location form and returns focus to its trigger. Removing the entry requires a separate confirmation. Cancel receives focus and returns you to Remove entry. Any unsent drafts are identified before removal.",
			},
		},
	},
} satisfies Meta<typeof RepositoryUnavailable>;
export default meta;
type Story = StoryObj<typeof meta>;

export const CancelLocation: Story = {
	globals: { theme: "Midnight" },
	play: async ({ canvas, userEvent, args }) => {
		await expectFullyVisible(await canvas.findByText("Z:/Work/Harbor"));
		const trigger = await canvas.findByRole("button", {
			name: "Locate folder",
		});
		await userEvent.click(trigger);
		const field = canvas.getByRole("textbox", {
			name: "New repository folder",
		});
		await expect(field).toHaveFocus();
		await userEvent.type(field, "Z:/Wrong{Escape}");
		await expect(
			canvas.getByRole("button", { name: "Locate folder" }),
		).toHaveFocus();
		await expect(canvas.getByText("Z:/Work/Harbor")).toBeVisible();
		await expect(args.retry).not.toHaveBeenCalled();
	},
};

export const Offline: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const panel = canvas.getByRole("region", {
			name: "Repository unavailable",
		});
		await waitFor(async () => {
			await expect(getComputedStyle(panel).opacity).toBe("1");
		});
		await expect(await canvas.findByText("Z:/Work/Harbor")).toBeVisible();
		await userEvent.click(canvas.getByRole("button", { name: "Remove entry" }));
		await expect(canvas.getByRole("status")).toHaveTextContent(
			"All files on disk",
		);
		await expect(canvas.getByRole("button", { name: "Cancel" })).toHaveFocus();
		await userEvent.keyboard("{Enter}");
		await expect(
			canvas.getByRole("button", { name: "Remove entry" }),
		).toHaveFocus();
		await expect(canvas.getByText("Z:/Work/Harbor")).toBeVisible();
		await userEvent.click(canvas.getByRole("button", { name: "Try again" }));
		await expect(args.retry).toHaveBeenCalledTimes(1);
	},
};
export const Checking: Story = {
	args: { checking: true },
	play: async ({ canvas }) => {
		const panel = canvas.getByRole("region", {
			name: "Repository unavailable",
		});
		await waitFor(async () => {
			await expect(getComputedStyle(panel).opacity).toBe("1");
		});
		await expect(
			canvas.getByRole("button", { name: /Checking/ }),
		).toBeDisabled();
		await expect(
			canvas.getByRole("button", { name: "Open another repository" }),
		).toBeEnabled();
	},
};

function WatchedRepository() {
	const access = useRepositoryAvailability(sampleRepository.id);
	const { status } = useRemoteSyncStatus(access.readyId, "main");
	if (access.error) {
		return (
			<RepositoryUnavailable
				checking={access.checking}
				error={access.error}
				retry={access.retry}
			/>
		);
	}
	return (
		<>
			<output>{access.readyId ? "Harbor connected" : "Checking folder"}</output>
			{status && (
				<p>{syncActionLabel("Pull", status.behindCount, "incoming")}</p>
			)}
		</>
	);
}

export const DriveReturns: Story = {
	parameters: {
		docs: {
			description: {
				story:
					"The open tab rechecks its saved path when the folder disappears or returns. The alert clears and remote counts refresh after a successful check. If the entire parent drive is offline, refocus the window or use Try again after reconnecting.",
			},
		},
	},
	beforeEach: () => {
		clearRemoteSyncStatusCache();
		setDriveConnected(true);
		return () => {
			setDriveConnected(true);
			clearRemoteSyncStatusCache();
		};
	},
	render: () => <WatchedRepository />,
	play: async ({ canvas }) => {
		await canvas.findByText("Harbor connected");
		await canvas.findByText("Pull, 2 incoming commits");
		setDriveConnected(false);
		const alert = await canvas.findByRole("alert");
		await expect(alert).toHaveTextContent(
			"drive containing this repository is offline",
		);
		await waitFor(async () => {
			await expect(canvas.getByText("Z:/Work/Harbor")).toBeVisible();
		});
		await expect(
			canvas.getByRole("button", { name: "Try again" }),
		).toBeEnabled();
		setDriveConnected(true, 1);
		await expect(
			await canvas.findByText("Pull, 1 incoming commit"),
		).toBeVisible();
		await expect(await canvas.findByText("Harbor connected")).toBeVisible();
		await expect(canvas.queryByRole("alert")).not.toBeInTheDocument();
	},
};
