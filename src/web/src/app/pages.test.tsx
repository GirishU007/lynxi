// src/web/src/app/pages.test.tsx
// The three screens, with the API and the router replaced: what a clinician sees and what leaves the browser.
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import ChildPage from "./children/[id]/page";
import NewChildPage from "./children/new/page";
import ChildrenPage from "./page";
import { Pathway } from "@/components/Pathway";
import { lea, renderIn } from "@/test-helpers";

const api = vi.hoisted(() => ({ listChildren: vi.fn(), listClinicians: vi.fn(), listAlerts: vi.fn(), getChild: vi.fn(), createChild: vi.fn(), markAlertRead: vi.fn() }));
const session = vi.hoisted(() => ({ isPrescriber: true }));
vi.mock("@lynxi/api-client", async (original) => ({ ...(await original<typeof import("@lynxi/api-client")>()), ...api }));
vi.mock("next/navigation", () => ({ useRouter: () => ({ push: vi.fn() }), useParams: () => ({ id: "11111111-1111-1111-1111-111111111111" }), usePathname: () => "/" }));
vi.mock("next/link", () => ({ default: ({ href, children }: { href: string; children: ReactNode }) => <a href={href}>{children}</a> }));
vi.mock("@/lib/auth", () => ({ useSession: () => ({ me: { id: "c1", name: "Dr Claire Vasseur", practiceName: "Cabinet", today: "2026-11-24", isPrescriber: session.isPrescriber, clinicianRole: "Ophthalmologist" }, signOut: vi.fn() }) }));

const answer = (data: unknown, status = 200) => ({ status, data, headers: new Headers() });
const child = (firstName: string, lastName: string, status: string, leadClinicianId = "c1") => ({ ...lea().summary, id: firstName, firstName, lastName, status, leadClinicianId });

beforeEach(() => {
  Object.values(api).forEach((call) => call.mockReset());
  session.isPrescriber = true;
  api.listClinicians.mockResolvedValue(answer([{ id: "c1", name: "Dr Claire Vasseur", role: "Ophthalmologist" }, { id: "c2", name: "Marion Delmas", role: "Orthoptist" }, { id: "c3", name: "Practice Admin", role: "PracticeAdmin" }]));
  api.listAlerts.mockResolvedValue(answer([{ id: "a1", childId: "Noah", childFirstName: "Noah", childLastName: "Bernard", flag: "LowAdherence", raisedAt: "2026-11-24T08:00:00Z", readAt: null }]));
});

describe("children list", () => {
  beforeEach(() => api.listChildren.mockResolvedValue(answer([child("Noah", "Bernard", "Attention", "c2"), child("Léa", "Martin", "OnTrack"), child("Adam", "Lefèvre", "Watch")])));

  it("counts every child whatever the filter, and filters by status, clinician and name without accents", async () => {
    renderIn(<ChildrenPage />);
    expect(await screen.findByRole("link", { name: "Léa Martin" })).toHaveAttribute("href", "/children/Léa");
    const rows = () => screen.getAllByRole("row").slice(1).map((r) => within(r).getByRole("link").textContent);
    expect(rows()).toEqual(["Noah Bernard", "Léa Martin", "Adam Lefèvre"]); // the API's order is kept

    await userEvent.click(screen.getByRole("button", { name: "Watch 1" }));
    expect(rows()).toEqual(["Adam Lefèvre"]);
    expect(screen.getByRole("button", { name: "All 3" })).toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: "All 3" }));

    await userEvent.selectOptions(screen.getByLabelText("Filter by clinician"), "c2");
    expect(rows()).toEqual(["Noah Bernard"]);
    expect(screen.queryByRole("option", { name: "Practice Admin" })).toBeNull();
    await userEvent.selectOptions(screen.getByLabelText("Filter by clinician"), "all");

    await userEvent.type(screen.getByLabelText("Search by name"), "lefev");
    expect(rows()).toEqual(["Adam Lefèvre"]);
    await userEvent.type(screen.getByLabelText("Search by name"), "zzz");
    expect(screen.getByText("No children match these filters.")).toBeInTheDocument();
  });

  it("shows the bell's unread count and marks an alert read when it is opened", async () => {
    api.markAlertRead.mockResolvedValue(answer(undefined, 204));
    renderIn(<ChildrenPage />);
    await waitFor(() => expect(screen.getByTestId("unread")).toHaveTextContent("1 unread"));
    await userEvent.click(screen.getByRole("button", { name: /Alerts/ }));
    await userEvent.click(screen.getByRole("button", { name: /Noah Bernard: low adherence/ }));
    await waitFor(() => expect(api.markAlertRead).toHaveBeenCalledWith("a1"));
  });
});

describe("child's file", () => {
  it("offers a prescriber the actions of the current phase only", async () => {
    api.getChild.mockResolvedValue(answer(lea()));
    renderIn(<ChildPage />);
    expect(await screen.findByRole("button", { name: "Change regime" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Start consolidation" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Complete treatment" })).toBeNull();
    expect(screen.getByTestId("family-notified")).toHaveTextContent("No change pending");
  });

  it("is read only for the practice administrator: no action, no note field, no invitation", async () => {
    session.isPrescriber = false;
    api.getChild.mockResolvedValue(answer(lea({ guardianName: null })));
    renderIn(<ChildPage />);
    expect(await screen.findByText(/Read only/)).toBeInTheDocument();
    for (const name of ["Change regime", "Record control", "Start consolidation", "Add", "Create an invitation code"]) expect(screen.queryByRole("button", { name })).toBeNull();
  });

  it("lists time sent in late and says when the family has seen a change", async () => {
    api.getChild.mockResolvedValue(answer(lea({ lateSynced: [{ day: "2026-11-20", minutes: 360, syncedDay: "2026-11-24" }], instruction: { kind: "RegimeChange", sentDay: "2026-11-23", acknowledged: true, readAt: "2026-11-23T18:00:00Z", regime: "AllDay", filter: null, clinicianName: "Dr Claire Vasseur", message: null } })));
    renderIn(<ChildPage />);
    expect(await screen.findByText("6 h for 20 Nov 2026, sent 24 Nov 2026")).toBeInTheDocument();
    expect(screen.getByTestId("family-notified")).toHaveTextContent("Seen by the family");
  });
});

describe("pathway", () => {
  it("shows each step's state, with acuity on the ones done and dates on the ones to come", () => {
    const controls = lea().controls.map((c) => (c.kind === "Month1" ? { ...c, state: "Overdue" as const } : c));
    renderIn(<Pathway child={lea({ controls })} />);
    const steps = screen.getAllByRole("listitem").map((li) => `${li.className.replace("step ", "")}: ${li.textContent}`);
    expect(steps).toEqual([
      "Done: First visit20 Oct 2026 · VA 3/10",
      "Done: 10 days30 Oct 2026 · VA 4/10",
      "Overdue: 1 monthOverdue, was 19 Nov 2026",
      "Upcoming: 2 monthsDue 20 Dec 2026",
      "Upcoming: 3 monthsDue 19 Jan 2027",
      "Upcoming: ConsolidationRyser or Press-On filter",
      "Upcoming: Final controlVisual acuity, then close",
    ]);
  });
});

describe("first visit form", () => {
  it("starts with no clinical choice made and refuses to send until each is made", async () => {
    renderIn(<NewChildPage />);
    for (const label of ["Amblyopic eye", "Cause", "Regime", "Patch type", "Acuity, amblyopic eye"]) expect(screen.getByLabelText<HTMLSelectElement>(label).value).toBe("");
    await userEvent.type(screen.getByLabelText("First name"), "Zoé");
    await userEvent.click(screen.getByRole("button", { name: "Create the file and the invitation code" }));
    expect(screen.getByRole("alert")).toHaveTextContent(/Fill in first name/);
    expect(api.createChild).not.toHaveBeenCalled();
  });

  it("sends what was entered and ends on the invitation code", async () => {
    const created = lea();
    created.summary = { ...created.summary, firstName: "Zoé", lastName: "Durand" };
    api.createChild.mockResolvedValue(answer({ child: created, invite: { code: "ABCD2345", expiresAt: "2026-12-08T10:00:00Z" } }, 201));
    renderIn(<NewChildPage />);
    await userEvent.type(screen.getByLabelText("First name"), " Zoé ");
    await userEvent.type(screen.getByLabelText("Last name"), "Durand");
    await userEvent.type(screen.getByLabelText("Date of birth"), "2022-05-04");
    await userEvent.selectOptions(screen.getByLabelText("Amblyopic eye"), "Right");
    await userEvent.selectOptions(screen.getByLabelText("Cause"), "Mixed");
    await userEvent.selectOptions(screen.getByLabelText("Regime"), "SchoolHours");
    await userEvent.selectOptions(screen.getByLabelText("Patch type"), "Silicone");
    await userEvent.selectOptions(screen.getByLabelText("Acuity, amblyopic eye"), "none");
    await userEvent.click(screen.getByRole("button", { name: "Create the file and the invitation code" }));
    expect(await screen.findByTestId("invite-code")).toHaveTextContent("ABCD2345");
    expect(api.createChild).toHaveBeenCalledWith({
      firstName: "Zoé", lastName: "Durand", dateOfBirth: "2022-05-04", amblyopicEye: "Right", cause: "Mixed", wearsGlasses: false, leadClinicianId: "c1",
      regime: "SchoolHours", patchType: "Silicone", prescriptionNote: null, acuityTenths: null, notMeasurable: true, test: "Symbols", fellowEyeTenths: null, langScore: null, tnoResult: null,
    });
  });
});
