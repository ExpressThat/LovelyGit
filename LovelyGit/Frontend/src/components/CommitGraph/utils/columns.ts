import {
	COL_MIN,
	COL_ORDER,
	type ColKey,
	GRAPH_PADDING_LEFT,
	LANE_GAP,
} from "../constants";

type Widths = Record<ColKey, number>;

function total(widths: Widths) {
	return COL_ORDER.reduce((sum, key) => sum + widths[key], 0);
}

export const graphTableMinimum = total(COL_MIN);

export function laneWidth(laneCount: number) {
	return GRAPH_PADDING_LEFT + (laneCount + 2) * LANE_GAP;
}

export function resolveWidths(
	targetWidth: number,
	preferred: Widths | null,
	laneCount: number,
): Widths {
	const width = Math.max(graphTableMinimum, Math.floor(targetWidth));
	const next = preferred
		? { ...preferred }
		: {
				branch: Math.max(
					COL_MIN.branch,
					Math.min(280, Math.floor(width * 0.2)),
				),
				graph: Math.max(
					COL_MIN.graph,
					Math.min(380, laneWidth(laneCount), Math.floor(width * 0.19)),
				),
				message: COL_MIN.message,
				hash: COL_MIN.hash,
				author: Math.max(
					COL_MIN.author,
					Math.min(240, Math.floor(width * 0.19)),
				),
			};

	// Keep the saved layout intact so widening the window restores it.
	let overflow = total(next) - width;
	if (overflow <= 0) {
		next.message -= overflow;
		return next;
	}
	for (const key of ["message", "graph", "author", "branch", "hash"] as const) {
		const delta = Math.min(next[key] - COL_MIN[key], overflow);
		next[key] -= delta;
		overflow -= delta;
		if (!overflow) break;
	}
	return next;
}

export function columnBounds(widths: Widths, key: ColKey) {
	const right = COL_ORDER[COL_ORDER.indexOf(key) + 1];
	return {
		min: right ? COL_MIN[key] : widths[key],
		max: right ? widths[key] + widths[right] - COL_MIN[right] : widths[key],
	};
}

export function resizePair(widths: Widths, key: ColKey, delta: number) {
	const { min, max } = columnBounds(widths, key);
	const left = Math.min(max, Math.max(min, widths[key] + Math.round(delta)));
	if (left === widths[key]) return widths;
	const right = COL_ORDER[COL_ORDER.indexOf(key) + 1];
	return {
		...widths,
		[key]: left,
		[right]: widths[right] - (left - widths[key]),
	};
}
