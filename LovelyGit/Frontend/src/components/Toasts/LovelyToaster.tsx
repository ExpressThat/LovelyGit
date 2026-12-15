import { useId, useSyncExternalStore } from "react";
import { createPortal } from "react-dom";
import {
	AlertTriangle,
	CircleCheck,
	CircleX,
	Info,
	LoaderCircle,
	X,
} from "@/components/icons/lovelyIcons";
import {
	AnimatePresence,
	motion,
	useIsPresent,
	useReducedMotion,
} from "@/lib/motion";
import {
	getToastSnapshot,
	subscribeToToasts,
	type ToastKind,
	type ToastRecord,
} from "@/lib/toast";
import { cn } from "@/lib/utils";
import { useToastDock } from "./toastDock";
import { useNotificationInteraction } from "./useNotificationInteraction";

export function LovelyToaster() {
	const toasts = useSyncExternalStore(
		subscribeToToasts,
		getToastSnapshot,
		getToastSnapshot,
	);
	const dock = useToastDock();
	const stack = <NotificationStack docked={Boolean(dock)} toasts={toasts} />;
	return dock ? createPortal(stack, dock) : stack;
}

function NotificationStack({
	toasts,
	docked,
}: {
	toasts: readonly ToastRecord[];
	docked: boolean;
}) {
	const { dismiss, regionProps } = useNotificationInteraction(!toasts.length);
	return (
		<section
			{...regionProps}
			aria-label="Notifications"
			className={cn(
				"custom-scrollbar flex flex-col gap-1.5 overflow-x-hidden overflow-y-auto empty:hidden",
				docked
					? "max-h-[min(24dvh,10rem)] border-b bg-popover px-2 py-1.5"
					: "fixed right-3 bottom-3 z-100 max-h-[50dvh] w-[min(24rem,calc(100vw-1.5rem))] rounded-lg shadow-lg",
			)}
		>
			<AnimatePresence initial={false}>
				{[...toasts].reverse().map((item) => (
					<Notice
						key={item.id}
						item={item}
						docked={docked}
						dismiss={(button) => dismiss(item.id, button)}
					/>
				))}
			</AnimatePresence>
		</section>
	);
}

function Notice({
	item,
	docked,
	dismiss,
}: {
	item: ToastRecord;
	docked: boolean;
	dismiss: (button: HTMLButtonElement) => void;
}) {
	const reduceMotion = useReducedMotion();
	const present = useIsPresent();
	const messageId = useId();
	return (
		<motion.div
			animate={{ opacity: 1, scale: 1, y: 0 }}
			className={cn(
				"flex min-w-0 shrink-0 items-start gap-2 rounded-lg border border-border",
				docked
					? "bg-card px-2 py-1 text-card-foreground"
					: "bg-popover p-2.5 text-popover-foreground",
			)}
			exit={reduceMotion ? { opacity: 0 } : { opacity: 0, scale: 0.98 }}
			inert={!present}
			aria-hidden={!present || undefined}
			initial={reduceMotion ? false : { opacity: 0, scale: 0.98, y: 4 }}
			layout={reduceMotion ? false : "position"}
			transition={{ duration: reduceMotion ? 0 : 0.16 }}
		>
			<ToastIcon kind={item.kind} />
			<div
				id={messageId}
				className="min-w-0 flex-1 py-1 text-sm [overflow-wrap:anywhere]"
				aria-atomic="true"
				role={item.kind === "error" ? "alert" : "status"}
			>
				<div className="font-medium leading-5">{item.message}</div>
				{item.description && (
					<div className="mt-0.5 text-xs leading-4 text-muted-foreground">
						{item.description}
					</div>
				)}
			</div>
			<button
				type="button"
				data-dismiss-toast={present ? "" : undefined}
				aria-label="Dismiss notification"
				aria-describedby={messageId}
				className="sticky top-0 inline-flex size-6 shrink-0 items-center justify-center rounded text-muted-foreground transition-colors hover:bg-accent hover:text-foreground focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-ring motion-reduce:transition-none"
				onClick={(event) => dismiss(event.currentTarget)}
				onKeyDown={(event) => {
					if (event.key !== "Escape" || event.defaultPrevented) return;
					event.preventDefault();
					event.stopPropagation();
					dismiss(event.currentTarget);
				}}
			>
				<X aria-hidden="true" className="size-3.5" />
			</button>
		</motion.div>
	);
}

function ToastIcon({ kind }: { kind: ToastKind }) {
	const Icon = {
		error: CircleX,
		info: Info,
		loading: LoaderCircle,
		success: CircleCheck,
		warning: AlertTriangle,
	}[kind];
	return (
		<Icon
			aria-hidden="true"
			className={cn(
				"mt-1.5 size-4 shrink-0",
				kind === "error" ? "text-destructive" : "text-primary",
				kind === "loading" && "motion-safe:animate-spin",
			)}
		/>
	);
}
