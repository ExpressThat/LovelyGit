import { type ReactNode, useId, useRef } from "react";
import {
	EyeOff,
	FileSearch,
	HardDrive,
	History,
} from "@/components/icons/lovelyIcons";
import {
	ContextMenu,
	ContextMenuContent,
	ContextMenuGroup,
	ContextMenuItem,
	ContextMenuLabel,
	ContextMenuSeparator,
	ContextMenuTrigger,
} from "@/components/ui/context-menu";
import { preloadFileBlameDialog } from "@/lib/fileBlameDialogLoader";

export function FileHistoryContextMenu({
	children,
	onOpenBlame,
	onOpen,
	path,
	displayPath = path,
	accessiblePath = displayPath,
	canBlame = true,
	enableKeyboardTrigger = false,
	blameLabel = "View line blame…",
	onIgnoreLocal,
	onIgnoreShared,
}: {
	children: ReactNode;
	accessiblePath?: string;
	canBlame?: boolean;
	enableKeyboardTrigger?: boolean;
	onOpenBlame: () => void;
	onOpen: () => void;
	path: string;
	displayPath?: string;
	blameLabel?: string;
	onIgnoreLocal?: () => void;
	onIgnoreShared?: () => void;
}) {
	const menuId = useId();
	const keyboardOpenRef = useRef(false);
	const keyboardReturnFocusRef = useRef<HTMLElement | null>(null);
	const restoreFocusOnCloseRef = useRef(false);
	return (
		<ContextMenu
			onOpenChange={(open, details) => {
				if (!open) {
					restoreFocusOnCloseRef.current = details.reason === "escape-key";
				}
			}}
			onOpenChangeComplete={(open) => {
				if (open && keyboardOpenRef.current) {
					document
						.getElementById(menuId)
						?.querySelector<HTMLElement>(
							'[role="menuitem"]:not([aria-disabled="true"])',
						)
						?.focus();
				}
				if (!open && restoreFocusOnCloseRef.current) {
					keyboardReturnFocusRef.current?.focus();
				}
				if (!open) {
					keyboardReturnFocusRef.current = null;
					restoreFocusOnCloseRef.current = false;
				}
				keyboardOpenRef.current = false;
			}}
		>
			<ContextMenuTrigger
				className="block w-full"
				onContextMenuCapture={preloadFileBlameDialog}
				onFocusCapture={preloadFileBlameDialog}
				onKeyDown={
					enableKeyboardTrigger
						? (event) => {
								const isContextMenuKey = event.key === "ContextMenu";
								const isShiftF10 = event.key === "F10" && event.shiftKey;
								if (!isContextMenuKey && !isShiftF10) return;

								event.preventDefault();
								keyboardOpenRef.current = true;
								keyboardReturnFocusRef.current =
									event.target instanceof HTMLElement
										? event.target
										: event.currentTarget;
								const bounds = event.currentTarget.getBoundingClientRect();
								event.currentTarget.dispatchEvent(
									new MouseEvent("contextmenu", {
										bubbles: true,
										cancelable: true,
										clientX: bounds.left + Math.min(bounds.width / 2, 16),
										clientY: bounds.top + bounds.height / 2,
									}),
								);
							}
						: undefined
				}
				onMouseEnter={preloadFileBlameDialog}
				onPointerEnter={preloadFileBlameDialog}
			>
				{children}
			</ContextMenuTrigger>
			<ContextMenuContent
				aria-label={`Actions for ${accessiblePath}`}
				id={menuId}
			>
				<ContextMenuGroup>
					<ContextMenuLabel className="max-w-64 truncate" title={displayPath}>
						{displayPath}
					</ContextMenuLabel>
				</ContextMenuGroup>
				<ContextMenuItem aria-label="View file history" onClick={onOpen}>
					<History aria-hidden="true" />
					View file history…
				</ContextMenuItem>
				<ContextMenuItem
					aria-label={blameLabel.replace(/…$/, "")}
					disabled={!canBlame}
					onClick={onOpenBlame}
				>
					<FileSearch aria-hidden="true" />
					{blameLabel}
				</ContextMenuItem>
				{onIgnoreLocal && onIgnoreShared ? (
					<>
						<ContextMenuSeparator />
						<ContextMenuGroup>
							<ContextMenuLabel>Ignore untracked file</ContextMenuLabel>
							<ContextMenuItem
								aria-label="Add exact path to .gitignore"
								onClick={onIgnoreShared}
							>
								<EyeOff aria-hidden="true" />
								Add exact path to .gitignore
							</ContextMenuItem>
							<ContextMenuItem
								aria-label="Ignore exact path locally"
								onClick={onIgnoreLocal}
							>
								<HardDrive aria-hidden="true" />
								Ignore exact path locally
							</ContextMenuItem>
						</ContextMenuGroup>
					</>
				) : null}
			</ContextMenuContent>
		</ContextMenu>
	);
}
