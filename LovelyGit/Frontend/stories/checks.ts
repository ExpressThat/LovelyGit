import { expect, waitFor } from "storybook/test";

// Synthetic clicks bypass hit testing. Check the middle and both sides of
// the control so neighboring overlays cannot silently steal pointer input.
export async function expectPointerTarget(element: HTMLElement) {
	const rect = element.getBoundingClientRect();
	for (const fraction of [0.15, 0.5, 0.85]) {
		const hit = element.ownerDocument.elementFromPoint(
			rect.left + rect.width * fraction,
			rect.top + rect.height / 2,
		);
		await expect(element.contains(hit)).toBe(true);
	}
}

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

export async function expectFullyVisible(element: HTMLElement) {
	await waitFor(async () => {
		await expect(element).toBeVisible();
		for (
			let current: HTMLElement | null = element;
			current;
			current = current.parentElement
		) {
			if (getComputedStyle(current).opacity !== "1") {
				throw new Error("Waiting for the text transition to finish");
			}
		}
	});
}
