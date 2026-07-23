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
	canBlame = true,
	enableKeyboardTrigger = false,
	onOpenBlame,
	onOpen,
	path,
	blameLabel = "View line blame…",
	onIgnoreLocal,
	onIgnoreShared,
}: {
	children: ReactNode;
	canBlame?: boolean;
	enableKeyboardTrigger?: boolean;
	onOpenBlame: () => void;
	onOpen: () => void;
	path: string;
	blameLabel?: string;
	onIgnoreLocal?: () => void;
	onIgnoreShared?: () => void;
}) {
	const menuId = useId();
	const keyboardOpenRef = useRef(false);
	return (
		<ContextMenu
			onOpenChangeComplete={(open) => {
				if (open && keyboardOpenRef.current) {
					document
						.getElementById(menuId)
						?.querySelector<HTMLElement>(
							'[role="menuitem"]:not([aria-disabled="true"])',
						)
						?.focus();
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
			<ContextMenuContent aria-label={`Actions for ${path}`} id={menuId}>
				<ContextMenuGroup>
					<ContextMenuLabel className="max-w-64 truncate" title={path}>
						{path}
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
