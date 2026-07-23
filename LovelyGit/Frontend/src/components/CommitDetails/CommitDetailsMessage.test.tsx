// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { CommitDetailsMessage } from "./CommitDetailsMessage";

describe("CommitDetailsMessage", () => {
	it("wraps uninterrupted text without creating horizontal scrolling", () => {
		render(<CommitDetailsMessage message={"x".repeat(500)} />);

		const message = screen.getByText("x".repeat(500));
		expect(message).toHaveClass(
			"overflow-x-hidden",
			"whitespace-pre-wrap",
			"break-words",
			"[overflow-wrap:anywhere]",
		);
	});

	it("renders nothing for an empty message", () => {
		const { container } = render(<CommitDetailsMessage message="" />);

		expect(container).toBeEmptyDOMElement();
	});
});
