import type { ReactNode } from "react";

export type ToastId = string | number;
export type ToastKind = "error" | "info" | "loading" | "success" | "warning";

export type ToastOptions = {
	description?: ReactNode;
	duration?: number;
	id?: ToastId;
};

export type ToastRecord = Readonly<{
	description?: ReactNode;
	id: ToastId;
	kind: ToastKind;
	message: ReactNode;
}>;

const maximumVisibleToasts = 4;
const defaultDurationMs = 4_000;
const listeners = new Set<() => void>();
const timers = new Map<ToastId, ReturnType<typeof setTimeout>>();
let nextId = 0;
let snapshot: readonly ToastRecord[] = Object.freeze([]);

function publish() {
	for (const listener of listeners) listener();
}

function clearTimer(id: ToastId) {
	const timer = timers.get(id);
	if (timer !== undefined) clearTimeout(timer);
	timers.delete(id);
}

function remove(id: ToastId) {
	const next = snapshot.filter((item) => item.id !== id);
	if (next.length === snapshot.length) return;
	clearTimer(id);
	snapshot = Object.freeze(next);
	publish();
}

function show(
	kind: ToastKind,
	message: ReactNode,
	options: ToastOptions = {},
): ToastId {
	const id = options.id ?? `lovely-toast-${++nextId}`;
	clearTimer(id);
	const item = Object.freeze({
		description: options.description,
		id,
		kind,
		message,
	});
	const existingIndex = snapshot.findIndex((toast) => toast.id === id);
	const next = [...snapshot];
	if (existingIndex >= 0) next[existingIndex] = item;
	else next.push(item);
	while (next.length > maximumVisibleToasts) {
		clearTimer(next.shift()?.id ?? id);
	}
	snapshot = Object.freeze(next);
	const duration = options.duration ?? defaultDurationMs;
	if (kind !== "loading" && duration > 0 && Number.isFinite(duration)) {
		timers.set(
			id,
			setTimeout(() => remove(id), duration),
		);
	}
	publish();
	return id;
}

export const toast = {
	dismiss: remove,
	error: (message: ReactNode, options?: ToastOptions) =>
		show("error", message, options),
	info: (message: ReactNode, options?: ToastOptions) =>
		show("info", message, options),
	loading: (message: ReactNode, options?: ToastOptions) =>
		show("loading", message, options),
	success: (message: ReactNode, options?: ToastOptions) =>
		show("success", message, options),
	warning: (message: ReactNode, options?: ToastOptions) =>
		show("warning", message, options),
};

export function getToastSnapshot(): readonly ToastRecord[] {
	return snapshot;
}

export function subscribeToToasts(listener: () => void): () => void {
	listeners.add(listener);
	return () => listeners.delete(listener);
}

export function resetToastsForTests() {
	for (const id of timers.keys()) clearTimer(id);
	snapshot = Object.freeze([]);
	nextId = 0;
	publish();
}
