import type {
	SparseCheckoutAction,
	SparseCheckoutState,
} from "@/generated/types";
import type { NativeRequestBodies } from "@/lib/nativeMessaging/types";
import { resetToastsForTests } from "@/lib/toast";

type Scenario = {
	text?: string;
	cone?: boolean;
	blockRead?: boolean;
	offline?: boolean;
	reject?: SparseCheckoutAction;
};
const examples = new Map<string, Scenario>();
export function showSparse(id: string, example: Scenario) {
	examples.set(id, { ...example });
	return () => {
		examples.delete(id);
		resetToastsForTests();
	};
}

export async function sparseRequest(
	command: "GetSparseCheckoutState" | "ManageSparseCheckout",
	body: unknown,
): Promise<SparseCheckoutState> {
	const { repositoryId, action, coneMode, patternText } =
		body as NativeRequestBodies["ManageSparseCheckout"];
	const scenario = examples.get(repositoryId);
	if (!scenario) throw new Error("Missing sparse checkout example.");
	if (command === "GetSparseCheckoutState") {
		if (scenario.blockRead) return new Promise(() => {});
		if (scenario.offline) {
			scenario.offline = false;
			throw new Error("The drive is offline.");
		}
	} else {
		if (action === scenario.reject) {
			scenario.reject = undefined;
			throw new Error(
				action === "Set"
					? "Sparse checkout could delete ignored files such as 'src/dev.local'. Include the directory or move the files outside the repository before trying again."
					: "The index is locked.",
			);
		}
		scenario.text = action === "Set" ? patternText : "";
		scenario.cone = coneMode;
	}
	return {
		enabled: !!scenario.text,
		coneMode: scenario.cone ?? true,
		patternText: scenario.text ?? "",
		patternCount: scenario.text?.split("\n").length ?? 0,
		patternTextGzipBase64: "",
	};
}
