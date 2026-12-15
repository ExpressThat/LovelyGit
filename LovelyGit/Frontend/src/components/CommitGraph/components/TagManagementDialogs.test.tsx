// @vitest-environment jsdom

import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, it, vi } from "vitest";
import { sendRequestWithResponse } from "@/lib/commands";
import { useTagMutations } from "../hooks/useTagMutations";
import { TagContextMenu } from "./TagContextMenu";
import { TagManagementDialogs } from "./TagManagementDialogs";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));

function Tags({ hash, id }: { hash: string; id: string }) {
	const controller = useTagMutations({
		onRepositoryChanged: vi.fn(),
		repositoryId: id,
		remoteName: null,
	});
	return (
		<>
			<TagContextMenu
				commitHash={hash}
				disabled={false}
				onAction={controller.manageTag}
				onCreateBranch={vi.fn()}
				remoteName={null}
				tagName="harbor"
			>
				<button type="button">Tag harbor</button>
			</TagContextMenu>
			<TagManagementDialogs
				controller={controller}
				existingTagNames={["harbor"]}
				onCreateOpenChange={vi.fn()}
				onRepositoryChanged={vi.fn()}
				remoteName={null}
				repositoryId={id}
				tagCommit={null}
			/>
		</>
	);
}

it("keeps the selected tag commit across ref refreshes and drops its confirmation on tab change", async () => {
	const user = userEvent.setup();
	const first = "1".repeat(40);
	const second = "2".repeat(40);
	vi.mocked(sendRequestWithResponse).mockResolvedValue({
		commitHash: first,
		subject: "Review the first commit",
	});
	const view = render(<Tags hash={first} id="repo" />);
	fireEvent.contextMenu(screen.getByRole("button", { name: "Tag harbor" }));
	await user.click(await screen.findByText("Checkout harbor detached…"));
	await waitFor(() => expect(screen.getByText(first)).toBeVisible());
	view.rerender(<Tags hash={second} id="repo" />);
	expect(screen.getByText(first)).toBeVisible();
	expect(screen.queryByText(second)).not.toBeInTheDocument();

	view.rerender(<Tags hash={second} id="another" />);
	await waitFor(() =>
		expect(screen.queryByRole("dialog")).not.toBeInTheDocument(),
	);
	view.rerender(<Tags hash={second} id="repo" />);
	expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
	expect(sendRequestWithResponse).toHaveBeenCalledOnce();
	expect(sendRequestWithResponse).toHaveBeenCalledWith({
		commandType: "ReviewTagCheckout",
		arguments: {
			repositoryId: "repo",
			tagName: "harbor",
			selectedObjectHash: first,
		},
	});
});
