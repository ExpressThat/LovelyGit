// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { CommitSignatureBadge } from "./CommitSignatureBadge";

describe("CommitSignatureBadge", () => {
	it("labels signature presence without claiming verification", () => {
		render(<CommitSignatureBadge kind="Ssh" />);

		const label =
			"SSH signature present; cryptographic verification not performed";
		const badge = screen.getByLabelText(label);
		expect(badge).toHaveTextContent("SSH · unverified");
		expect(badge).toHaveAttribute("title", label);
		expect(badge).toHaveClass("bg-muted", "text-muted-foreground");
	});

	it("renders a compact accessible badge for graph rows", () => {
		render(<CommitSignatureBadge compact kind="OpenPgp" />);

		expect(
			screen.getByLabelText(
				"OpenPGP signature present; cryptographic verification not performed",
			),
		).toBeVisible();
		expect(screen.queryByText("OpenPGP")).not.toBeInTheDocument();
	});

	it("explains an unrecognized signature without implying validity", () => {
		render(<CommitSignatureBadge kind="Unknown" />);

		expect(
			screen.getByLabelText(
				"Signature present; type unknown; cryptographic verification not performed",
			),
		).toHaveTextContent("Signature · unverified");
	});

	it("does not render for unsigned commits", () => {
		const { container } = render(<CommitSignatureBadge kind="None" />);
		expect(container).toBeEmptyDOMElement();
	});
});
