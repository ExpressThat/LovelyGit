import { expect, waitFor } from "storybook/test";

export async function expectFocused(element: HTMLElement) {
	await waitFor(() => expect(element).toHaveFocus());
	await expect(element).toBeVisible();
}

export async function expectFits(element: HTMLElement) {
	await waitFor(async () => {
		await expect(element.scrollWidth).toBeLessThanOrEqual(
			element.clientWidth + 1,
		);
	});
}
