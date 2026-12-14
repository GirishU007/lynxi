// src/web/src/components/Dialogs.test.tsx
import { ApiError } from "@lynxi/api-client";
import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { CompleteDialog, ConsolidationDialog, ControlDialog, RegimeDialog } from "./Dialogs";
import { lea, renderIn } from "@/test-helpers";

const api = vi.hoisted(() => ({ changeRegime: vi.fn(), recordVisit: vi.fn(), startConsolidation: vi.fn(), completeTreatment: vi.fn() }));
vi.mock("@lynxi/api-client", async (original) => ({ ...(await original<typeof import("@lynxi/api-client")>()), ...api }));

const saved = (page = lea()) => ({ status: 200, data: page, headers: new Headers() });
const id = lea().summary.id;

beforeEach(() => Object.values(api).forEach((call) => call.mockReset()));

describe("RegimeDialog", () => {
  it("sends the chosen regime and the message, then closes", async () => {
    api.changeRegime.mockResolvedValue(saved());
    const onClose = vi.fn();
    renderIn(<RegimeDialog child={lea()} onClose={onClose} />);
    expect(screen.getByRole("option", { name: "6 hours a day (current)" })).toBeInTheDocument();
    await userEvent.selectOptions(screen.getByLabelText("Regime"), "AllDay");
    await userEvent.type(screen.getByLabelText("Message to the family"), "  Progress is slow.  ");
    await userEvent.click(screen.getByRole("button", { name: "Save and notify family" }));
    await waitFor(() => expect(onClose).toHaveBeenCalled());
    expect(api.changeRegime).toHaveBeenCalledWith(id, { regime: "AllDay", messageToFamily: "Progress is slow." });
  });

  it("prescribes nothing the clinician did not pick: opens empty, refuses to save, and the current regime cannot be chosen", async () => {
    api.changeRegime.mockResolvedValue(saved());
    renderIn(<RegimeDialog child={lea()} onClose={vi.fn()} />);
    expect(screen.getByLabelText<HTMLSelectElement>("Regime").value).toBe("");
    expect(screen.getByRole("option", { name: "6 hours a day (current)" })).toBeDisabled();
    await userEvent.click(screen.getByRole("button", { name: "Save and notify family" }));
    expect(screen.getByRole("alert")).toHaveTextContent("Choose a value before saving.");
    expect(api.changeRegime).not.toHaveBeenCalled();
    await userEvent.selectOptions(screen.getByLabelText("Regime"), "SchoolHours");
    await userEvent.click(screen.getByRole("button", { name: "Save and notify family" }));
    await waitFor(() => expect(api.changeRegime).toHaveBeenCalledWith(id, { regime: "SchoolHours", messageToFamily: null })); // no empty message
  });

  it("keeps the cursor in the message when the page behind it refreshes", async () => {
    const view = renderIn(<RegimeDialog child={lea()} onClose={() => {}} />);
    const message = screen.getByLabelText("Message to the family");
    await userEvent.type(message, "Pro");
    view.rerender(<RegimeDialog child={lea({ streakDays: 5 })} onClose={() => {}} />); // a live update: new data, new onClose
    await userEvent.keyboard("gress");
    expect(message).toHaveValue("Progress");
    expect(screen.getByLabelText<HTMLSelectElement>("Regime").value).toBe("");
  });

  it("shows the API's refusal in French and stays open", async () => {
    api.changeRegime.mockRejectedValue(new ApiError(422, "SameRegime", {}));
    const onClose = vi.fn();
    renderIn(<RegimeDialog child={lea()} onClose={onClose} />, "fr");
    await userEvent.selectOptions(screen.getByLabelText("Rythme"), "AllDay");
    await userEvent.click(screen.getByRole("button", { name: "Enregistrer et prévenir la famille" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("C'est déjà le rythme en cours.");
    expect(onClose).not.toHaveBeenCalled();
  });

  it("explains a refused role and a file changed by someone else", async () => {
    api.changeRegime.mockRejectedValueOnce(new ApiError(403, undefined, {})).mockRejectedValueOnce(new ApiError(409, undefined, {}));
    renderIn(<RegimeDialog child={lea()} onClose={vi.fn()} />);
    await userEvent.selectOptions(screen.getByLabelText("Regime"), "AllDay");
    await userEvent.click(screen.getByRole("button", { name: "Save and notify family" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Your role does not allow this action.");
    await userEvent.click(screen.getByRole("button", { name: "Save and notify family" }));
    await waitFor(() => expect(screen.getByRole("alert")).toHaveTextContent("The file changed in the meantime."));
  });

  it("closes on Escape without saving", async () => {
    const onClose = vi.fn();
    renderIn(<RegimeDialog child={lea()} onClose={onClose} />);
    await userEvent.keyboard("{Escape}");
    expect(onClose).toHaveBeenCalled();
    expect(api.changeRegime).not.toHaveBeenCalled();
  });
});

describe("ControlDialog", () => {
  it("offers only the controls not yet recorded, the next one first", () => {
    renderIn(<ControlDialog child={lea()} onClose={vi.fn()} />);
    const options = [...screen.getByLabelText<HTMLSelectElement>("Control").options].map((o) => o.textContent);
    expect(options).toEqual(["1 month (due 19 Nov 2026)", "2 months (due 20 Dec 2026)", "3 months (due 19 Jan 2027)"]);
  });

  it("asks for an acuity before calling the API", async () => {
    renderIn(<ControlDialog child={lea()} onClose={vi.fn()} />);
    await userEvent.click(screen.getByRole("button", { name: "Save control" }));
    expect(screen.getByRole("alert")).toHaveTextContent('Every control needs a visual acuity, or "not measurable".');
    expect(api.recordVisit).not.toHaveBeenCalled();
  });

  it("records tenths, or not measurable with no figure", async () => {
    api.recordVisit.mockResolvedValue(saved());
    const first = renderIn(<ControlDialog child={lea()} onClose={vi.fn()} />);
    await userEvent.selectOptions(screen.getByLabelText("Visual acuity"), "6");
    await userEvent.selectOptions(screen.getByLabelText("Test"), "Letters");
    await userEvent.click(screen.getByRole("button", { name: "Save control" }));
    await waitFor(() => expect(api.recordVisit).toHaveBeenCalledWith(id, { kind: "Month1", acuityTenths: 6, notMeasurable: false, test: "Letters" }));
    first.unmount();

    renderIn(<ControlDialog child={lea()} onClose={vi.fn()} />);
    await userEvent.selectOptions(screen.getByLabelText("Visual acuity"), "none");
    await userEvent.click(screen.getByRole("button", { name: "Save control" }));
    await waitFor(() => expect(api.recordVisit).toHaveBeenLastCalledWith(id, { kind: "Month1", acuityTenths: null, notMeasurable: true, test: "Symbols" }));
  });

  it("offers the final control during consolidation, selected", () => {
    const child = lea({ consolidation: { filter: "Ryser", startDate: "2026-11-20" } });
    child.summary.phase = "Consolidation";
    renderIn(<ControlDialog child={child} onClose={vi.fn()} />);
    expect(screen.getByLabelText<HTMLSelectElement>("Control").value).toBe("Final");
  });

  it("cannot save when every control is recorded", () => {
    const child = lea();
    child.controls = child.controls.map((c) => ({ ...c, state: "Done" as const }));
    renderIn(<ControlDialog child={child} onClose={vi.fn()} />);
    expect(screen.getByRole("button", { name: "Save control" })).toBeDisabled();
    expect(screen.getByRole("alert")).toHaveTextContent("All controls are already recorded.");
  });
});

describe("ConsolidationDialog and CompleteDialog", () => {
  it("starts consolidation with the chosen filter", async () => {
    api.startConsolidation.mockResolvedValue(saved());
    renderIn(<ConsolidationDialog child={lea()} onClose={vi.fn()} />);
    await userEvent.click(screen.getByRole("button", { name: "Start consolidation" }));
    expect(api.startConsolidation).not.toHaveBeenCalled(); // no filter is assumed
    await userEvent.selectOptions(screen.getByLabelText("Filter"), "PressOn");
    await userEvent.click(screen.getByRole("button", { name: "Start consolidation" }));
    await waitFor(() => expect(api.startConsolidation).toHaveBeenCalledWith(id, { filter: "PressOn" }));
  });

  it("says why treatment cannot be completed yet", async () => {
    api.completeTreatment.mockRejectedValue(new ApiError(422, "FinalControlMissing", {}));
    renderIn(<CompleteDialog child={lea()} onClose={vi.fn()} />);
    await userEvent.click(screen.getByRole("button", { name: "Complete treatment" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Record the final control before completing treatment.");
  });
});
