import { lfsRequest } from "./lfsFixture";
import { sparseRequest } from "./sparseFixture";
import { submoduleRequest } from "./submoduleFixture";

export function managerRequest(
	command:
		| "GetGitLfsState"
		| "ManageGitLfs"
		| "GetSubmodules"
		| "ManageSubmodule"
		| "GetSparseCheckoutState"
		| "ManageSparseCheckout",
	body: unknown,
) {
	switch (command) {
		case "GetGitLfsState":
		case "ManageGitLfs":
			return lfsRequest(command, body);
		case "GetSubmodules":
		case "ManageSubmodule":
			return submoduleRequest(command, body);
		case "GetSparseCheckoutState":
		case "ManageSparseCheckout":
			return sparseRequest(command, body);
	}
}
