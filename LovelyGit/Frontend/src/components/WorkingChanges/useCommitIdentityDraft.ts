import { type FormEvent, useEffect, useRef, useState } from "react";
import type { GitCommitIdentity } from "@/generated/types";

export function useCommitIdentityDraft(
	identity: GitCommitIdentity | null,
	open: boolean,
	isSaving: boolean,
	error: string | null,
	onEdit?: () => void,
) {
	const [name, setName] = useState(identity?.name ?? "");
	const [email, setEmail] = useState(identity?.email ?? "");
	const nameRef = useRef<HTMLInputElement>(null);
	const emailRef = useRef<HTMLInputElement>(null);
	const retry = useRef<HTMLButtonElement>(null);
	const positioned = useRef(false);
	const emailError = !!error && /commit email/i.test(error);
	const nameError = !!error && /commit name|name to record/i.test(error);
	const initialFocus = !identity ? retry : emailError ? emailRef : nameRef;

	useEffect(() => {
		positioned.current = false;
		if (!open || !identity) return;
		setName(identity.name ?? "");
		setEmail(identity.email ?? "");
		nameRef.current?.focus();
	}, [identity, open]);
	useEffect(() => {
		if (!open || !error || isSaving) return;
		if (!identity) retry.current?.focus();
		else if (emailError) emailRef.current?.focus();
		else nameRef.current?.focus();
	}, [identity, open, error, isSaving, emailError]);

	const ready = !!identity && !isSaving && !!name.trim() && !!email.trim();

	function positionName() {
		const field = nameRef.current;
		if (positioned.current || !field) return;
		field.setSelectionRange(0, 0);
		field.scrollLeft = 0;
		positioned.current = true;
	}
	function field(invalid: boolean, setValue: (value: string) => void) {
		return {
			"aria-invalid": invalid,
			"aria-errormessage": invalid ? "commit-identity-error" : undefined,
			onInput: (event: FormEvent<HTMLInputElement>) => {
				if (error) onEdit?.();
				setValue(event.currentTarget.value);
			},
		};
	}
	return {
		initialFocus,
		name,
		email,
		ready,
		retry,
		nameInput: {
			...field(nameError, setName),
			ref: nameRef,
			onFocus: positionName,
			value: name,
		},
		emailInput: { ...field(emailError, setEmail), ref: emailRef, value: email },
	};
}
