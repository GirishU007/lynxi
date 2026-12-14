// src/web/src/components/Chart.test.tsx
import { describe, expect, it } from "vitest";
import { Chart, barLevel } from "./Chart";
import { renderIn } from "@/test-helpers";

describe("barLevel", () => {
  it("compares a day with what was prescribed", () => {
    expect(barLevel(0, 360)).toBe("none");
    expect(barLevel(179, 360)).toBe("low");
    expect(barLevel(180, 360)).toBe("half");
    expect(barLevel(360, 360)).toBe("full");
    expect(barLevel(419, 360)).toBe("full");
    expect(barLevel(420, 360)).toBe("over"); // an hour past the alarm
  });

  it("does not judge a day with nothing prescribed", () => {
    expect(barLevel(0, 0)).toBe("none");
    expect(barLevel(45, 0)).toBe("free");
  });
});

describe("Chart", () => {
  const days = [
    { day: "2026-11-21", loggedMinutes: 360, prescribedMinutes: 360 },
    { day: "2026-11-22", loggedMinutes: 0, prescribedMinutes: 360 },
    { day: "2026-11-23", loggedMinutes: 200, prescribedMinutes: 480 },
    { day: "2026-11-24", loggedMinutes: 0, prescribedMinutes: 0 },
  ];

  it("draws one mark per prescribed day, a thin red one where nothing was recorded, and none where nothing was prescribed", () => {
    const { container } = renderIn(<Chart days={days} label="Hours patched" />);
    const levels = [...container.querySelectorAll("rect")].map((r) => r.getAttribute("data-level"));
    expect(levels).toEqual(["full", "none", "low"]);
    expect(container.querySelectorAll("rect")[1]?.getAttribute("height")).toBe("3");
  });

  it("gives each bar its figures in words, in the reader's language", () => {
    const english = renderIn(<Chart days={days} label="Hours patched" />, "en");
    expect(english.container.querySelector("rect title")?.textContent).toBe("21 Nov 2026: 6 h of 6 h");
    expect(english.container.querySelectorAll("rect title")[1]?.textContent).toBe("22 Nov 2026: nothing recorded");
    english.unmount();
    const french = renderIn(<Chart days={days} label="Heures" />, "fr");
    expect(french.container.querySelector("rect title")?.textContent).toBe("21 nov. 2026 : 6 h sur 6 h");
  });

  it("steps the prescribed line when the regime changes and breaks it where nothing is prescribed", () => {
    const { getByTestId } = renderIn(<Chart days={days} label="Hours patched" />);
    const path = getByTestId("prescribed-line").getAttribute("d") ?? "";
    expect(path.match(/M/g)).toHaveLength(2); // six hours, then eight
    expect(path.match(/H/g)).toHaveLength(3); // three prescribed days
  });

  it("gives screen readers the same figures as a table, and survives an empty month", () => {
    const full = renderIn(<Chart days={days} label="Hours patched per day" />);
    const table = full.getByRole("table", { name: "Hours patched per day" });
    expect([...table.querySelectorAll("tbody tr")].map((r) => r.textContent)).toEqual(["21 Nov 20266 h6 h", "22 Nov 20260 min6 h", "23 Nov 20263 h 208 h", "24 Nov 20260 min0 min"]);
    full.unmount();
    const empty = renderIn(<Chart days={[]} label="Hours patched per day" />);
    expect(empty.container.querySelectorAll("rect")).toHaveLength(0);
  });
});
