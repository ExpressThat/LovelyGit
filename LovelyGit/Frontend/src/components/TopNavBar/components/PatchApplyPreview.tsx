import { useId } from "react";
import { Checkbox } from "@/components/ui/checkbox";
import type { PatchPreviewResponse } from "@/generated/types";
import { PatchFileList } from "./PatchFileList";

export function PatchApplyPreview({
	disabled,
	onReverseChange,
	onStageChangesChange,
	preview,
	reverse,
	stageChanges,
}: {
	disabled: boolean;
	onReverseChange: (checked: boolean) => void;
	onStageChangesChange: (checked: boolean) => void;
	preview: PatchPreviewResponse;
	reverse: boolean;
	stageChanges: boolean;
}) {
	return (
		<>
			<div
				aria-live="polite"
				aria-atomic="true"
				className="grid grid-cols-3 gap-2"
			>
				<Metric label="Files" value={preview.files.length} />
				<Metric
					className="text-emerald-800 dark:text-emerald-300"
					label="Additions"
					value={`+${reverse ? preview.totalDeletions : preview.totalAdditions}`}
				/>
				<Metric
					className="text-rose-800 dark:text-rose-300"
					label="Deletions"
					value={`−${reverse ? preview.totalAdditions : preview.totalDeletions}`}
				/>
			</div>
			<PatchFileList files={preview.files} reverse={reverse} />
			{preview.isTruncated ? (
				<p className="text-muted-foreground text-xs">
					Preview limited to the first {preview.files.length.toLocaleString()}{" "}
					file{preview.files.length === 1 ? "" : "s"}.
				</p>
			) : null}
			<div className="grid gap-3 rounded-lg border bg-card p-3">
				<Option
					checked={stageChanges}
					description="Update the index as well as the working tree."
					disabled={disabled}
					label="Stage applied changes"
					onChange={onStageChangesChange}
				/>
				<Option
					checked={reverse}
					description="Apply the inverse of every change in this patch."
					disabled={disabled}
					label="Reverse patch"
					onChange={onReverseChange}
				/>
			</div>
		</>
	);
}

function Metric({
	className = "",
	label,
	value,
}: {
	className?: string;
	label: string;
	value: number | string;
}) {
	return (
		<div className="min-w-0 rounded-lg border bg-card p-2 [overflow-wrap:anywhere] sm:p-3">
			<div className={`font-semibold text-lg ${className}`}>{value}</div>
			<div className="text-muted-foreground text-xs">{label}</div>
		</div>
	);
}

function Option({
	checked,
	description,
	disabled,
	label,
	onChange,
}: {
	checked: boolean;
	description: string;
	disabled: boolean;
	label: string;
	onChange: (checked: boolean) => void;
}) {
	const id = useId();
	return (
		<div className="flex items-start gap-3">
			<Checkbox
				aria-describedby={`${id}-help`}
				checked={checked}
				disabled={disabled}
				id={id}
				onCheckedChange={(value) => onChange(value === true)}
			/>
			<div>
				<label className="block font-medium text-sm" htmlFor={id}>
					{label}
				</label>
				<span id={`${id}-help`} className="text-muted-foreground text-xs">
					{description}
				</span>
			</div>
		</div>
	);
}
