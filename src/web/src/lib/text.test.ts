// src/web/src/lib/text.test.ts
import { ApiError, FlagCode, RuleViolation } from "@lynxi/api-client";
import { describe, expect, it } from "vitest";
import { en } from "./en";
import { formatDay, formatMinutes, num } from "./format";
import { fr } from "./fr";
import { translator } from "./i18n";
import { safePath } from "./auth";
import { ageText, errorKey, flagText, historyText, plain } from "./text";

const t = translator("en");

describe("wording", () => {
  it("has every sentence in both languages, with the same placeholders", () => {
    const holes = (s: string) => (s.match(/\{\w+\}/g) ?? []).sort().join();
    for (const key of Object.keys(fr) as (keyof typeof fr)[]) {
      expect(en[key], key).toBeTruthy();
      expect(holes(en[key]), key).toBe(holes(fr[key]));
    }
  });

  it("has a sentence for every flag the API can send and every rule a clinician can break", () => {
    for (const code of Object.values(FlagCode)) expect(fr).toHaveProperty(`flag.${code}`);
    for (const code of Object.values(FlagCode)) expect(fr).toHaveProperty(`bell.flag.${code}`);
    const clinicianRules = Object.values(RuleViolation).filter((c) => !c.startsWith("Session") && !["InvalidSessionMinutes", "GiftNotAvailable"].includes(c));
    for (const code of clinicianRules) expect(fr).toHaveProperty(`refusal.${code}`);
  });

  it("never mentions a model, a prediction or a diagnosis", () => {
    for (const sentence of [...Object.values(fr), ...Object.values(en)]) expect(sentence.toLowerCase()).not.toMatch(/diagnos|prédi|predict|risk|risque/);
  });
});

describe("formatting", () => {
  it("writes days as 24 Oct 2026 and 24 oct. 2026", () => {
    expect(formatDay("2026-10-24", "en")).toBe("24 Oct 2026");
    expect(formatDay("2026-10-24", "fr")).toBe("24 oct. 2026");
    expect(formatDay("2026-01-01", "en", false)).toBe("1 Jan");
  });

  it("writes durations in hours and minutes", () => {
    expect([formatMinutes(45), formatMinutes(360), formatMinutes(395), formatMinutes(0)]).toEqual(["45 min", "6 h", "6 h 35", "0 min"]);
  });

  it("reads the contract's number-or-string fields", () => {
    expect([num(5), num("5"), num(null), num(""), num("x")]).toEqual([5, 5, null, null, null]);
  });
});

describe("sentences from codes", () => {
  it("words each flag from its numbers", () => {
    const flag = { severity: "High" as const, days: null, percent: null, minutes: null, day: null, control: null };
    expect(flagText({ ...flag, code: "NoLogs", days: 4 }, t, "en")).toBe("No patching recorded for 4 days");
    expect(flagText({ ...flag, code: "LowAdherence", percent: 35 }, t, "en")).toBe("5-day adherence 35%");
    expect(flagText({ ...flag, code: "OverTime", minutes: 75, day: "2026-11-22" }, t, "en")).toBe("Patch kept on 1 h 15 past the alarm (22 Nov 2026)");
    expect(flagText({ ...flag, code: "ControlOverdue", control: "Month1", day: "2026-11-10" }, translator("fr"), "fr")).toBe("Contrôle « 1 mois » en retard (prévu le 10 nov. 2026)");
  });

  it("words the file's history, and still shows a line it does not know", () => {
    expect(historyText({ at: "", actor: "", action: "RegimeChanged", data: '{"from":"SixHours","to":"AllDay"}' }, t)).toBe("Regime changed: 6 h / day → All day");
    expect(historyText({ at: "", actor: "", action: "SomethingNew", data: "not json" }, t)).toBe("File changed");
  });

  it("falls back to a neutral sentence for a flag this build does not know", () => {
    expect(flagText({ code: "Brand" as never, severity: "High", days: null, percent: null, minutes: null, day: null, control: null }, t, "en")).toBe("Flag to check");
  });

  it("says 1 year and 5 years, and searches without accents", () => {
    expect([ageText(1, t), ageText(5, t), ageText(1, translator("fr"))]).toEqual(["1 year", "5 years", "1 an"]);
    expect(plain("Léa Lefèvre")).toBe("lea lefevre");
  });

  it("returns from sign-in only to a path inside the site", () => {
    expect(["/children/1", "//evil.example", "/\\evil.example", "https://evil.example", 5].map(safePath)).toEqual(["/children/1", "/", "/", "/", "/"]);
  });

  it("chooses the sentence for a failed call", () => {
    expect(errorKey(new ApiError(422, "SameRegime", {}))).toBe("refusal.SameRegime");
    expect(errorKey(new ApiError(422, "BrandNewRule", {}))).toBe("refusal.other");
    expect(errorKey(new ApiError(409, undefined, {}))).toBe("error.conflict");
    expect(errorKey(new TypeError("Failed to fetch"))).toBe("error.network");
  });
});
