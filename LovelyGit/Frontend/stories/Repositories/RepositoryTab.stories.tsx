import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, waitFor } from "storybook/test";
import { RepositoryTab } from "@/components/TopNavBar/components/RepositoryTab";
import { sampleRepository } from "../../.storybook/fixtureBridge";
import { expectFocused, expectPointerTarget } from "../checks";

const meta = {
	title: "Repositories/RepositoryTab",
	component: RepositoryTab,
	args: {
		repository: sampleRepository,
		currentRepositoryId: null,
		isLoadingRepositories: false,
		closeRepository: fn(async () => {}),
		setCurrentRepositoryId: fn(),
		onError: fn(),
	},
	parameters: {
		docs: {
			description: {
				component:
					"The repository name and its close action are sibling buttons. currentRepositoryId marks the selected name. Enter or Space starts confirmation. Tab, Escape and moving the pointer away cancel it. Loading disables both controls. Native failures go to onError.",
			},
		},
	},
} satisfies Meta<typeof RepositoryTab>;
export default meta;
type Story = StoryObj<typeof meta>;

export const KeyboardAndPointer: Story = {
	play: async ({ canvas, userEvent, args }) => {
		const select = canvas.getByRole("button", { name: "Harbor" });
		const close = canvas.getByRole("button", { name: "Close Harbor tab" });
		await expectPointerTarget(select);
		await expectPointerTarget(close);
		await userEvent.click(close);
		await expectFocused(canvas.getByRole("button", { name: /Sure/ }));
		await userEvent.unhover(close);
		await expect(close).toHaveAccessibleName("Close Harbor tab");
		await expect(args.closeRepository).not.toHaveBeenCalled();
		await expect(args.setCurrentRepositoryId).not.toHaveBeenCalled();
		select.focus();
		await userEvent.keyboard(" ");
		await expect(args.setCurrentRepositoryId).toHaveBeenCalledWith(
			sampleRepository.id,
		);
		await userEvent.tab();
		await userEvent.keyboard("{Enter}");
		await expectFocused(canvas.getByRole("button", { name: /Sure/ }));
	},
};

export const SelectedWhileLoading: Story = {
	args: {
		currentRepositoryId: sampleRepository.id,
		isLoadingRepositories: true,
	},
	play: async ({ canvas }) => {
		const select = canvas.getByRole("button", { name: "Harbor" });
		await expect(select).toHaveAttribute("aria-current", "page");
		await expect(select).toBeDisabled();
		await expect(
			canvas.getByRole("button", { name: "Close Harbor tab" }),
		).toBeDisabled();
	},
};

export const RetryAfterFailure: Story = {
	play: async ({ canvas, userEvent, args }) => {
		args.closeRepository.mockRejectedValueOnce(new Error("Saved list locked"));
		const close = canvas.getByRole("button", { name: "Close Harbor tab" });
		close.focus();
		await userEvent.keyboard("{Enter}{Enter}");
		await waitFor(() =>
			expect(args.onError).toHaveBeenLastCalledWith("Saved list locked"),
		);
		await expectFocused(close);
		await userEvent.keyboard("{Enter}{Enter}");
		await waitFor(() => expect(args.closeRepository).toHaveBeenCalledTimes(2));
		await expect(args.onError).toHaveBeenLastCalledWith(null);
		await expect(args.setCurrentRepositoryId).not.toHaveBeenCalled();
	},
};
