// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { CommitDetailsMessage } from "./CommitDetailsMessage";

describe("CommitDetailsMessage", () => {
	it("exposes the scrollable message as a named keyboard-focusable region", () => {
		render(<CommitDetailsMessage message={"Subject\n\nBody"} />);

		const message = screen.getByRole("region", { name: "Commit message" });
		expect(message).toHaveAttribute("tabindex", "0");
		expect(message.textContent).toBe("Body");
		expect(message).toHaveClass(
			"overflow-y-auto",
			"focus-visible:border-ring",
			"focus-visible:ring-2",
		);
	});

	it("wraps uninterrupted text without creating horizontal scrolling", () => {
		render(<CommitDetailsMessage message={`Subject\n\n${"x".repeat(500)}`} />);

		const message = screen.getByRole("region", { name: "Commit message" });
		expect(message).toHaveClass(
			"max-h-36",
			"min-[1000px]:max-h-56",
			"overflow-x-hidden",
		);
		expect(message.firstElementChild).toHaveClass(
			"whitespace-pre-wrap",
			"break-words",
			"[overflow-wrap:anywhere]",
		);
	});

	it("scrolls overflowing messages with keyboard navigation", () => {
		render(
			<CommitDetailsMessage message={`Subject\n\n${"line\n".repeat(100)}`} />,
		);

		const message = screen.getByRole("region", { name: "Commit message" });
		Object.defineProperties(message, {
			clientHeight: { configurable: true, value: 100 },
			scrollHeight: { configurable: true, value: 500 },
		});

		expect(fireEvent.keyDown(message, { key: "ArrowDown" })).toBe(false);
		expect(message.scrollTop).toBe(20);
		fireEvent.keyDown(message, { key: "PageDown" });
		expect(message.scrollTop).toBe(120);
		fireEvent.keyDown(message, { key: "End" });
		expect(message.scrollTop).toBe(400);
		fireEvent.keyDown(message, { key: "Home" });
		expect(message.scrollTop).toBe(0);
		fireEvent.keyDown(message, { key: "PageUp" });
		expect(message.scrollTop).toBe(0);
		fireEvent.keyDown(message, { key: "ArrowUp" });
		expect(message.scrollTop).toBe(0);
	});

	it("does not intercept navigation keys when the message fits", () => {
		render(<CommitDetailsMessage message={"Subject\n\nShort message"} />);

		const message = screen.getByRole("region", { name: "Commit message" });
		expect(fireEvent.keyDown(message, { key: "PageDown" })).toBe(true);
		expect(message.scrollTop).toBe(0);
	});

	it("renders nothing for an empty message", () => {
		const { container } = render(<CommitDetailsMessage message="" />);

		expect(container).toBeEmptyDOMElement();
	});

	it("does not repeat a subject-only message", () => {
		const { container } = render(
			<CommitDetailsMessage message={"Subject only\r\n"} />,
		);

		expect(container).toBeEmptyDOMElement();
	});

	it("extracts a CRLF description after leading and separating blank lines", () => {
		render(
			<CommitDetailsMessage
				message={"\r\nSubject\r\n\r\nFirst body line\r\nSecond body line\r\n"}
			/>,
		);

		expect(
			screen.getByRole("region", { name: "Commit message" }).textContent,
		).toBe("First body line\r\nSecond body line");
	});

	it("extracts a description from the rare CR-only form", () => {
		render(
			<CommitDetailsMessage message={"Subject\r\rFirst body\rSecond body\r"} />,
		);

		expect(
			screen.getByRole("region", { name: "Commit message" }).textContent,
		).toBe("First body\rSecond body");
	});

	it("exposes hidden formatting while preserving lines and natural RTL text", () => {
		render(
			<CommitDetailsMessage
				message={
					"Publish invoice-\u202etxt.exe\n\nzero\u200bwidth\nNatural Arabic: مرحبا"
				}
			/>,
		);

		expect(
			screen.getByRole("region", { name: "Commit message" }).textContent,
		).toBe("zero[U+200B]width\nNatural Arabic: مرحبا");
	});
});
