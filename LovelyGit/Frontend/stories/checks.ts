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

// A closing portal can disappear from the accessibility tree before its
// keyboard focus guards unmount. Check the DOM before handing control to axe.
export async function expectOverlayCleanup(canvasElement: HTMLElement) {
	const body = canvasElement.ownerDocument.body;
	await waitFor(async () => {
		await expect(
			body.querySelector(
				'[role="dialog"], [role="alertdialog"], [role="menu"], [data-base-ui-focus-guard]',
			),
		).toBeNull();
	});
}

export function parentOf(element: HTMLElement) {
	const parent = element.parentElement;
	if (!parent) throw new Error("Expected a mounted element with a parent");
	return parent;
}

export async function expectZoomedDialogFits(dialog: HTMLElement) {
	const doc = dialog.ownerDocument;
	const view = doc.defaultView;
	if (!view) throw new Error("The dialog must be attached to a window.");
	const style = doc.documentElement.style;
	const prior = style.zoom;
	try {
		style.zoom = "1.25";
		await waitFor(async () => {
			const bounds = dialog.getBoundingClientRect();
			await expect(bounds.top).toBeGreaterThanOrEqual(0);
			await expect(bounds.left).toBeGreaterThanOrEqual(0);
			await expect(bounds.right).toBeLessThanOrEqual(view.innerWidth);
			await expect(bounds.bottom).toBeLessThanOrEqual(view.innerHeight);
		});
	} finally {
		style.zoom = prior;
	}
}
