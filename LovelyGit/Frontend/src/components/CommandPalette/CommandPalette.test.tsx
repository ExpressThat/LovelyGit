// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, it, vi } from "vitest";
import { CommandPalette } from "./CommandPalette";

const context = vi.hoisted(() => ({
	currentRepository: { id: "selected", path: "Z:/gone" },
	currentRepositoryId: "selected",
	repositories: [{ id: "other", path: "C:/other", name: "Harbor" }],
	setCurrentRepositoryId: vi.fn(),
}));
vi.mock("@/lib/repositoryContext", () => ({
	useRepositoryContext: () => context,
}));

it("keeps unavailable repository commands inert while retaining navigation and path copying", async () => {
	const user = userEvent.setup();
	const actions = {
		onOpenChange: vi.fn(),
		onOpenCommitSearch: vi.fn(),
		onCreateBranch: vi.fn(),
		onManageRemotes: vi.fn(),
		onManageStashes: vi.fn(),
		onOpenSettings: vi.fn(),
		onOpenWorkingChanges: vi.fn(),
		onRefreshRepository: vi.fn(),
	};
	const view = render(
		<CommandPalette {...actions} open repositoryReady={false} />,
	);
	const working = await screen.findByRole("button", {
		name: /Open Working Changes/,
	});
	expect(working).toBeDisabled();
	expect(
		screen.getByRole("button", { name: /Copy Repository Path/ }),
	).toBeEnabled();
	await user.click(screen.getByRole("textbox", { name: "Search commands" }));
	await user.keyboard("{Enter}");
	expect(actions.onOpenWorkingChanges).not.toHaveBeenCalled();
	expect(actions.onOpenChange).not.toHaveBeenCalled();
	await user.click(screen.getByRole("button", { name: /Switch to Harbor/ }));
	expect(context.setCurrentRepositoryId).toHaveBeenCalledWith("other");
	expect(actions.onOpenChange).toHaveBeenCalledWith(false);

	view.rerender(<CommandPalette {...actions} open repositoryReady />);
	await user.click(
		screen.getByRole("button", { name: /Open Working Changes/ }),
	);
	expect(actions.onOpenWorkingChanges).toHaveBeenCalledOnce();
});
