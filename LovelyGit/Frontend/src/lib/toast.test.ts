import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
	getToastSnapshot,
	pauseToastExpiry,
	resetToastsForTests,
	subscribeToToasts,
	toast,
} from "./toast";

describe("toast store", () => {
	beforeEach(() => {
		vi.useFakeTimers();
		resetToastsForTests();
	});

	afterEach(() => {
		resetToastsForTests();
		vi.useRealTimers();
	});

	it("updates a loading notification in place and expires the result", () => {
		const listener = vi.fn();
		const unsubscribe = subscribeToToasts(listener);
		const id = toast.loading("Saving");

		expect(getToastSnapshot()).toMatchObject([
			{ id, kind: "loading", message: "Saving" },
		]);
		toast.success("Saved", { id });
		expect(getToastSnapshot()).toMatchObject([
			{ id, kind: "success", message: "Saved" },
		]);
		vi.advanceTimersByTime(4_000);
		expect(getToastSnapshot()).toEqual([]);
		expect(listener).toHaveBeenCalledTimes(3);
		unsubscribe();
	});

	it("retains descriptions and supports explicit dismissal", () => {
		const id = toast.warning("Merge paused", {
			description: "Resolve the remaining conflicts.",
			duration: 0,
		});

		expect(getToastSnapshot()[0]).toMatchObject({
			description: "Resolve the remaining conflicts.",
			id,
			kind: "warning",
		});
		toast.dismiss(id);
		expect(getToastSnapshot()).toEqual([]);
	});

	it("bounds retained notifications and clears evicted timers", () => {
		for (let index = 1; index <= 5; index++) {
			toast.info(`Message ${index}`);
		}

		expect(getToastSnapshot().map((item) => item.message)).toEqual([
			"Message 2",
			"Message 3",
			"Message 4",
			"Message 5",
		]);
		vi.runAllTimers();
		expect(getToastSnapshot()).toEqual([]);
	});
	it("expires only after every reader leaves and ignores repeated release", () => {
		toast.info("Reading", { duration: 5000 });
		vi.advanceTimersByTime(1550);
		const releaseHover = pauseToastExpiry();
		const releaseFocus = pauseToastExpiry();
		vi.advanceTimersByTime(8000);
		releaseHover();
		releaseHover();
		vi.advanceTimersByTime(5000);
		expect(getToastSnapshot()).toHaveLength(1);
		releaseFocus();
		vi.advanceTimersByTime(3449);
		expect(getToastSnapshot()).toHaveLength(1);
		vi.advanceTimersByTime(1);
		expect(getToastSnapshot()).toHaveLength(0);
	});
	it("keeps loading and untimed results, and never revives a dismissed or evicted timer", () => {
		const release = pauseToastExpiry();
		const removed = toast.error("Retry");
		toast.dismiss(removed);
		toast.info("Old");
		toast.info("Manual", { duration: 0 });
		toast.loading("Pending");
		toast.success("Transient");
		toast.info("Unlimited", { duration: Infinity });
		release();
		expect(vi.getTimerCount()).toBe(1);
		vi.runAllTimers();
		expect(getToastSnapshot().map((item) => item.message)).toEqual([
			"Manual",
			"Pending",
			"Unlimited",
		]);
	});
});
