import { useSyncExternalStore } from "react";
import {
	AlertTriangle,
	CircleCheck,
	CircleX,
	Info,
	LoaderCircle,
	X,
} from "@/components/icons/lovelyIcons";
import { AnimatePresence, motion, useReducedMotion } from "@/lib/motion";
import {
	getToastSnapshot,
	subscribeToToasts,
	type ToastKind,
	toast,
} from "@/lib/toast";
import { cn } from "@/lib/utils";

export function LovelyToaster() {
	const toasts = useSyncExternalStore(
		subscribeToToasts,
		getToastSnapshot,
		getToastSnapshot,
	);
	const reduceMotion = useReducedMotion();
	return (
		<section
			aria-label="Notifications"
			className="pointer-events-none fixed right-3 bottom-3 z-100 flex w-[min(24rem,calc(100vw-1.5rem))] flex-col gap-2"
		>
			<AnimatePresence initial={false}>
				{toasts.map((item) => (
					<motion.div
						animate={{ opacity: 1, scale: 1, y: 0 }}
						className="pointer-events-auto flex items-start gap-3 rounded-lg border border-border bg-popover p-3 text-popover-foreground shadow-lg ring-1 ring-foreground/5"
						exit={
							reduceMotion ? { opacity: 0 } : { opacity: 0, scale: 0.98, x: 18 }
						}
						initial={
							reduceMotion ? { opacity: 0 } : { opacity: 0, scale: 0.98, y: 8 }
						}
						key={item.id}
						layout={!reduceMotion}
						role={item.kind === "error" ? "alert" : "status"}
						transition={{ duration: reduceMotion ? 0 : 0.16 }}
					>
						<ToastIcon kind={item.kind} />
						<div className="min-w-0 flex-1 text-sm">
							<div className="font-medium leading-5">{item.message}</div>
							{item.description ? (
								<div className="mt-0.5 text-muted-foreground text-xs leading-4">
									{item.description}
								</div>
							) : null}
						</div>
						<button
							aria-label="Dismiss notification"
							className="rounded-sm p-0.5 text-muted-foreground transition-colors hover:bg-accent hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
							onClick={() => toast.dismiss(item.id)}
							type="button"
						>
							<X className="size-3.5" />
						</button>
					</motion.div>
				))}
			</AnimatePresence>
		</section>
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
				"mt-0.5 size-4",
				kind === "error" ? "text-destructive" : "text-primary",
				kind === "loading" && "animate-spin",
			)}
		/>
	);
}
