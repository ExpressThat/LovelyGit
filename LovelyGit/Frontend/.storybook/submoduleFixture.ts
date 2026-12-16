import type { GitSubmodule } from "@/generated/types";
import type { NativeRequestBodies } from "@/lib/nativeMessaging/types";

export const moduleRow: GitSubmodule = {
	name: "map-kit",
	path: "packages/map-kit",
	url: "../map-kit.git",
	branch: "main",
	expectedCommit: "ca1ef82".padEnd(40, "a"),
	currentCommit: "ca1ef82".padEnd(40, "a"),
	state: "Current",
	reviewId: "checkout-7",
};

export const moduleRows: GitSubmodule[] = [
	moduleRow,
	{
		...moduleRow,
		name: "ui-kit",
		path: "packages/ui-kit",
		url: "../ui-kit.git",
		currentCommit: "b0711ed".padEnd(40, "b"),
		reviewId: null,
		state: "DifferentCommit",
	},
	{
		...moduleRow,
		name: "icons",
		path: "packages/icons",
		url: "../icons.git",
		currentCommit: null,
		reviewId: null,
		state: "Uninitialized",
	},
];

type Fixture = {
	rows: GitSubmodule[];
	readFailure?: string;
	rejectFirst?: boolean;
	afterActionFailure?: string;
	waitForRead?: Promise<void>;
};

const states = new Map<string, Fixture>();

export function showSubmodules(id: string, fixture: Fixture) {
	states.set(id, { ...fixture, rows: fixture.rows.map((row) => ({ ...row })) });
	return () => {
		states.delete(id);
	};
}

export async function submoduleRequest(
	command: "GetSubmodules" | "ManageSubmodule",
	body: unknown,
) {
	const args = body as NativeRequestBodies["ManageSubmodule"];
	const state = states.get(args.repositoryId);
	if (!state) throw new Error("Missing submodule fixture.");
	if (command === "GetSubmodules") {
		await state.waitForRead;
		if (state.readFailure) {
			const error = state.readFailure;
			state.readFailure = undefined;
			throw new Error(error);
		}
		return state.rows.map((row) => ({ ...row }));
	}
	const row = state.rows.find((item) => item.path === args.path);
	if (!row) throw new Error("Unexpected submodule target.");
	if (args.action === "Deinitialize") {
		if (!row.reviewId || args.expectedReviewId !== row.reviewId)
			throw new Error("Refresh the list and review the checkout.");
		if (state.rejectFirst) {
			state.rejectFirst = false;
			throw new Error(
				"Move ignored files outside the submodule before trying again.",
			);
		}
		row.state = "Uninitialized";
		row.reviewId = null;
		row.currentCommit = null;
	} else if (args.action === "Initialize" || args.action === "Update") {
		row.state = "Current";
		row.currentCommit = row.expectedCommit;
		row.reviewId = "reviewed-again";
	}
	state.readFailure = state.afterActionFailure;
	state.afterActionFailure = undefined;
	return null;
}
