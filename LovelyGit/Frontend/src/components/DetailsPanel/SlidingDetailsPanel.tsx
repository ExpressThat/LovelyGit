import { type ReactNode, useLayoutEffect, useRef } from "react";
import { X } from "@/components/icons/lovelyIcons";
import { HorizontalPanelHandle } from "@/components/layout/HorizontalPanelHandle";
import { useHorizontalPanelResize } from "@/components/layout/useHorizontalPanelResize";
import { useWorkingChangesDock } from "@/components/Toasts/toastDock";
import { AnimatePresence, motion } from "@/lib/motion";
import { setSetting, useSetting } from "@/lib/settings/settingsStore";

export function SlidingDetailsPanel({
	children,
	contentKey,
	isCoveredOnCompact = false,
	isOpen,
	onClose,
	title,
}: {
	children: ReactNode;
	contentKey: string;
	isCoveredOnCompact?: boolean;
	isOpen: boolean;
	onClose: () => void;
	title: string;
}) {
	const savedWidth = useSetting("DetailsPanelWidth");
	const workingChanges = contentKey === "workingChanges";
	const dock = useWorkingChangesDock(
		isOpen && workingChanges,
		isCoveredOnCompact,
	);
	const closeButtonRef = useRef<HTMLButtonElement>(null);
	const compactOpenRef = useRef(false);
	const contentScrollRef = useRef<HTMLDivElement>(null);
	const returnFocusRef = useRef<HTMLElement | null>(null);
	const wasOpenRef = useRef(false);
	const resize = useHorizontalPanelResize({
		direction: -1,
		max: 800,
		min: 320,
		onCommit: (width) => void setSetting("DetailsPanelWidth", width),
		width: savedWidth,
	});
	useLayoutEffect(() => {
		if (!isOpen || isCoveredOnCompact) {
			compactOpenRef.current = false;
			return;
		}
		const compact = window.matchMedia?.("(max-width: 1000px)").matches ?? false;
		compactOpenRef.current = compact;
		if (!compact) return;
		const returnFocus =
			document.activeElement instanceof HTMLElement
				? document.activeElement
				: null;
		returnFocusRef.current = returnFocus;
		closeButtonRef.current?.focus();
	}, [isCoveredOnCompact, isOpen]);
	useLayoutEffect(() => {
		const wasOpen = wasOpenRef.current;
		wasOpenRef.current = isOpen;
		if (!isOpen && wasOpen) {
			const returnFocus = returnFocusRef.current;
			returnFocusRef.current = null;
			queueMicrotask(() => returnFocus?.focus());
		}
	}, [isOpen]);
	useLayoutEffect(() => {
		void contentKey;
		if (isOpen && contentScrollRef.current) {
			contentScrollRef.current.scrollTop = 0;
		}
	}, [contentKey, isOpen]);

	return (
		<AnimatePresence>
			{isOpen ? (
				<motion.aside
					animate={{ flexBasis: `${resize.width}px`, opacity: 1 }}
					aria-label={title}
					className={`relative z-10 flex h-full min-w-80 shrink border-l bg-popover text-popover-foreground shadow-xl max-[1000px]:absolute max-[1000px]:inset-0 max-[1000px]:z-40 max-[1000px]:min-w-0 max-[1000px]:border-l-0 ${
						isCoveredOnCompact
							? "max-[1000px]:invisible max-[1000px]:pointer-events-none"
							: ""
					}`}
					exit={{ flexBasis: "0px", opacity: 0 }}
					initial={{ flexBasis: "0px", opacity: 0 }}
					onKeyDown={(event) => {
						if (
							event.key !== "Escape" ||
							event.defaultPrevented ||
							!compactOpenRef.current
						) {
							return;
						}
						event.preventDefault();
						event.stopPropagation();
						onClose();
					}}
					// WebView2 exposes the aside as generic without the explicit landmark role.
					role="complementary"
					transition={{ duration: 0.22, ease: [0.22, 1, 0.36, 1] }}
				>
					<div className="max-[1000px]:hidden">
						<HorizontalPanelHandle
							label="Resize details panel"
							onPointerDown={resize.startResize}
							onResizeBy={(amount) => resize.resizeBy(-amount)}
							side="left"
						/>
					</div>
					<div className="flex h-full w-full min-w-0 flex-col overflow-hidden">
						<header className="flex h-11 shrink-0 items-center justify-between border-b px-3">
							<h2 className="truncate text-sm font-semibold leading-none text-foreground">
								{title}
							</h2>
							<button
								aria-label={`Close ${title.toLowerCase()}`}
								className="inline-flex size-7 items-center justify-center rounded-md text-muted-foreground hover:bg-accent hover:text-accent-foreground"
								onClick={onClose}
								ref={closeButtonRef}
								data-details-close
								title={`Close ${title.toLowerCase()}`}
								type="button"
							>
								<X aria-hidden="true" size={15} />
							</button>
						</header>
						{workingChanges && (
							<div ref={dock} className="shrink-0 empty:hidden" />
						)}
						<div
							className="custom-scrollbar min-h-0 flex-1 overflow-y-auto"
							data-details-panel-scroll
							ref={contentScrollRef}
						>
							{children}
						</div>
					</div>
				</motion.aside>
			) : null}
		</AnimatePresence>
	);
}
