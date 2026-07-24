// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { CommitDetailsDate } from "./CommitDetailsDate";

describe("CommitDetailsDate", () => {
	it("renders valid times semantically with canonical metadata", () => {
		const { container } = render(<CommitDetailsDate seconds={-1} />);

		const time = container.querySelector("time");
		expect(time).toHaveAttribute("datetime", "1969-12-31T23:59:59.000Z");
		expect(time).toHaveAttribute(
			"title",
			"Canonical time: 1969-12-31T23:59:59.000Z",
		);
	});

	it("explains a timestamp outside the supported range", () => {
		render(<CommitDetailsDate seconds={8_640_000_000_001} />);

		const invalid = screen.getByRole("note", {
			name: "Invalid commit timestamp",
		});
		expect(invalid).toHaveTextContent("Invalid timestamp");
		expect(invalid).toHaveAttribute(
			"title",
			"Git timestamp falls outside the supported date range.",
		);
	});
});
