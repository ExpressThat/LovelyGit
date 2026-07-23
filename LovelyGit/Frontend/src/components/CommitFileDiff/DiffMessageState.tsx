import type { ReactNode } from "react";

export function DiffMessageState({
	children,
	icon,
	title,
}: {
	children: ReactNode;
	icon: ReactNode;
	title: string;
}) {
	return (
		<div
			aria-label={title}
			className="m-4 flex items-start gap-3 rounded-lg border bg-card p-4 text-card-foreground shadow-xs"
			role="status"
		>
			<div className="flex size-9 shrink-0 items-center justify-center rounded-md border bg-muted text-primary">
				{icon}
			</div>
			<div className="min-w-0 pt-0.5">
				<p className="font-medium text-sm">{title}</p>
				<p className="mt-1 text-muted-foreground text-xs leading-relaxed">
					{children}
				</p>
			</div>
		</div>
	);
}
