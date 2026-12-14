// src/mobile/src/screens/screens.test.tsx
// The screens against a phone and server made of plain objects. Each test names the criterion it proves.
import { fireEvent, render, screen } from "@testing-library/react-native";
import type { ParentTodayDto } from "@lynxi/api-client";
import { AppContext, type Tab } from "../lib/app";
import { en } from "../lib/en";
import { fr } from "../lib/fr";
import { LanguageProvider, type Lang } from "../lib/i18n";
import { server } from "../lib/server";
import { Frame } from "../Tabs";
import { at, lea, world } from "../test-data";
import { Care } from "./Care";
import { band, Progress } from "./Progress";
import { Rewards } from "./Rewards";
import { Today } from "./Today";

jest.mock("../lib/sound", () => ({ startAlarmSound: jest.fn(), stopAlarmSound: jest.fn() }));
const sound = jest.requireMock("../lib/sound") as { startAlarmSound: jest.Mock; stopAlarmSound: jest.Mock };

const SCREENS = { today: Today, rewards: Rewards, progress: Progress, care: Care };

async function open(tab: Tab, child: ParentTodayDto, options: { lang?: Lang; now?: string; before?: (w: ReturnType<typeof world>) => Promise<void> } = {}) {
  const made = world(child);
  if (options.now) made.w.now = at(options.now);
  await made.store.start();
  await options.before?.(made);
  const went: Tab[] = [];
  const Screen = SCREENS[tab];
  const show = () => (
    <LanguageProvider initial={options.lang ?? "fr"}>
      <AppContext.Provider value={{ store: made.store, state: made.store.get(), now: made.w.now, go: (next) => went.push(next), signOut: () => {} }}>
        <Screen />
      </AppContext.Provider>
    </LanguageProvider>
  );
  const view = await render(show());
  return { ...made, went, again: () => view.rerender(show()) };
}

/** The whole app (tabs and alarm) for one moment; `again` shows it for the world's new moment. */
async function openApp(child: ParentTodayDto, before?: (w: ReturnType<typeof world>) => Promise<void>) {
  const made = world(child);
  await made.store.start();
  await before?.(made);
  const show = () => (
    <LanguageProvider initial="fr">
      <Frame store={made.store} state={made.store.get()} now={made.w.now} signOut={() => {}} />
    </LanguageProvider>
  );
  const view = await render(show());
  return { ...made, again: () => view.rerender(show()) };
}

beforeEach(() => jest.clearAllMocks());

describe("Today", () => {
  test("M1: shows the regime, the time done over the daily time, and the eye to cover with its label", async () => {
    await open("today", lea({ loggedMinutesToday: 300, eyeToCover: "Right" }));
    expect(screen.getByText("6 heures par jour")).toBeTruthy();
    expect(screen.getByTestId("ring-done").props.children).toBe("5 h");
    expect(screen.getByText("sur 6 h aujourd'hui")).toBeTruthy();
    expect(screen.getByTestId("avatar-Right")).toBeTruthy();
    expect(screen.getByLabelText("Dessin d'un enfant avec un cache sur l'œil droit")).toBeTruthy();
    expect(screen.getByText(/Couvrez l'œil droit de Léa \(OD\)/)).toBeTruthy();
  });

  test("M1: in consolidation there is no timer and the phase is explained", async () => {
    await open("today", lea({ phase: "Consolidation", prescription: null, consolidation: { filter: "Ryser", startDate: "2026-12-01" }, dailyMinutes: 0 }));
    expect(screen.getByText("Phase de consolidation")).toBeTruthy();
    expect(screen.getByText(/Le filtre Ryser sur les lunettes prend le relais/)).toBeTruthy();
    expect(screen.queryByTestId("timer-start")).toBeNull();
  });

  test("M2: there is no way to add time by hand (SME Q5): the screen has no field to type in", async () => {
    await open("today", lea());
    expect(JSON.stringify(screen.toJSON())).not.toMatch(/"type":"TextInput"/);
    expect(screen.getByText("Seul le minuteur enregistre le temps de port : votre clinicien peut s'y fier.")).toBeTruthy();
  });

  test("M2: Start runs the timer; Stop saves the session", async () => {
    const { w, store, again } = await open("today", lea());
    await fireEvent.press(screen.getByTestId("timer-start"));
    expect(store.get().timer?.startedAt).toBe(at("2026-12-14T08:00:00").toISOString());
    w.now = at("2026-12-14T08:30:00");
    await again();
    expect(screen.getByTestId("clock").props.children).toBe("00:30:00");
    await fireEvent.press(screen.getByTestId("timer-stop"));
    expect(w.sent[0]![0]!.stoppedAt).toBe(at("2026-12-14T08:30:00").toISOString());
  });

  test("M3: at the daily time the app says so and beeps, on whichever tab, until the timer is stopped (SME Q15)", async () => {
    const { w, store, again } = await openApp(lea({ loggedMinutesToday: 300 }), ({ store }) => store.startTimer(null));
    expect(screen.queryByTestId("alarm")).toBeNull();
    expect(sound.startAlarmSound).not.toHaveBeenCalled();

    // The child is looking at the gift when the time is reached.
    await fireEvent.press(screen.getByTestId("tab-rewards"));
    w.now = at("2026-12-14T09:00:00");
    await again();
    expect(screen.getByText("C'est l'heure !")).toBeTruthy();
    expect(sound.startAlarmSound).toHaveBeenCalled();

    // Changing tab does not silence it, and it is still due an hour later.
    sound.stopAlarmSound.mockClear();
    await fireEvent.press(screen.getByTestId("tab-care"));
    w.now = at("2026-12-14T10:00:00");
    await again();
    expect(screen.getByTestId("alarm")).toBeTruthy();
    expect(sound.stopAlarmSound).not.toHaveBeenCalled();

    w.server = lea({ loggedMinutesToday: 420, goalMetToday: true });
    await fireEvent.press(screen.getByTestId("alarm-stop"));
    await again();
    expect(store.get().timer).toBeNull();
    expect(screen.queryByTestId("alarm")).toBeNull();
    expect(sound.stopAlarmSound).toHaveBeenCalled();
  });

  test("M4: a skin report shows the three tips in the clinician's order, with no brand name", async () => {
    const { w } = await open("today", lea());
    w.hardDay = { skinTips: ["PatchSize", "RepairCream", "SiliconePatch"], bonusArmed: false };
    await fireEvent.press(screen.getByText("Journée difficile ?"));
    await fireEvent.press(screen.getByText("Peau irritée"));
    await fireEvent.press(screen.getByTestId("hard-send"));
    expect(w.calls).toContain("hardDay:Skin");
    const tips = (await screen.findAllByText(/^\d\. /)).map((node) => String(node.props.children));
    expect(tips).toEqual(["1. Essayez une autre taille de cache.", "2. Appliquez une crème réparatrice sur la peau la nuit.", "3. Passez à un cache en silicone."]);
    expect(JSON.stringify(fr) + JSON.stringify(en)).not.toMatch(/cicalfate/i);
  });

  test("M4: a refusal arms the brave bonus", async () => {
    const { w } = await open("today", lea());
    w.hardDay = { skinTips: [], bonusArmed: true };
    await fireEvent.press(screen.getByText("Journée difficile ?"));
    await fireEvent.press(screen.getByText("A refusé le cache"));
    await fireEvent.press(screen.getByTestId("hard-send"));
    expect(await screen.findByText("Bonus courage débloqué")).toBeTruthy();
  });

  test("M7: an unread instruction shows a banner that leads to Care", async () => {
    const instruction = { kind: "RegimeChange", sentDay: "2026-12-12", acknowledged: false, readAt: null, regime: "AllDay", filter: null, clinicianName: "Dr Claire Vasseur", message: "On passe à toute la journée." } as const;
    const { went } = await open("today", lea({ instruction }));
    await fireEvent.press(screen.getByTestId("instruction-banner"));
    expect(went).toEqual(["care"]);
  });

  test("offline: the screen says so and a run waiting on the phone is listed", async () => {
    await open("today", lea(), {
      before: async ({ w, store }) => {
        await store.startTimer(null);
        w.online = false;
        w.now = at("2026-12-14T09:00:00");
        await store.stopTimer();
      },
    });
    expect(screen.getByText(/Hors ligne/)).toBeTruthy();
    expect(screen.getByText(/En attente d'envoi/)).toBeTruthy();
    expect(screen.getByTestId("ring-done").props.children).toBe("1 h");
  });

  test("English shows English", async () => {
    await open("today", lea({ eyeToCover: "Left" }), { lang: "en" });
    expect(screen.getByText("Léa's patching")).toBeTruthy();
    expect(screen.getByLabelText("Drawing of a child with a patch on the left eye")).toBeTruthy();
    expect(screen.getByText(/Cover Léa's left eye \(LE\)/)).toBeTruthy();
  });
});

describe("Rewards (M5)", () => {
  test("locked until today's time is done, with the time remaining", async () => {
    await open("rewards", lea({ loggedMinutesToday: 300 }));
    expect(screen.getByText("Garde ton cache encore 1 h et il s'ouvre.")).toBeTruthy();
    expect(screen.queryByTestId("gift-button")).toBeNull();
  });

  test("opens once the time is done, and shows the treat", async () => {
    const { w, again } = await open("rewards", lea({ loggedMinutesToday: 360, goalMetToday: true }));
    await fireEvent.press(screen.getByTestId("gift-button"));
    expect(w.calls).toContain("openGift");
    await again();
    expect(screen.getByText("Nouvel autocollant !")).toBeTruthy();
    expect(screen.getByText("La récompense du jour : Une histoire en plus")).toBeTruthy();
    expect(screen.queryByTestId("gift-button")).toBeNull();
  });
});

test("Rewards: a gift opened yesterday does not show as opened today when the phone is offline", async () => {
  await open("rewards", lea({ today: "2026-12-13", rewards: { treat: "Une histoire", stickers: [], openedToday: true, bonusArmedToday: true } }), { before: async ({ w }) => void (w.online = false) });
  expect(screen.queryByText("Cadeau du jour ouvert")).toBeNull();
  expect(screen.getByText("Cadeau du jour")).toBeTruthy();
  expect(screen.queryByText(/Bonus courage/)).toBeNull();
});

describe("Progress (M6)", () => {
  test("shows adherence over 5 and 28 days, the grid and the next control, and nothing about acuity", async () => {
    await open("progress", lea());
    expect(screen.getByText("82 %")).toBeTruthy();
    expect(screen.getByText("76 %")).toBeTruthy();
    expect(screen.getAllByTestId(/^day-/)).toHaveLength(28);
    expect(screen.getByText("20 déc. 2026 (contrôle à 1 mois) avec Dr Claire Vasseur")).toBeTruthy();
  });

  test("rule 4: no sentence in either language can mention visual acuity, and the server sends this app none", () => {
    expect(JSON.stringify(fr) + JSON.stringify(en)).not.toMatch(/acuit|\/10|dixième|tenths/i);
    expect(Object.keys(lea()).join(" ")).not.toMatch(/acuity/i);
  });

  test("a day's colour follows its share of the prescribed time", () => {
    expect([null, 0, 20, 50, 99, 100].map(band)).toEqual(["none", "zero", "low", "part", "part", "full"]);
  });
});

describe("Care (M7)", () => {
  const instruction = { kind: "RegimeChange", sentDay: "2026-12-12", acknowledged: false, readAt: null, regime: "AllDay", filter: null, clinicianName: "Dr Claire Vasseur", message: "On passe à toute la journée." } as const;

  test("shows the new regime, the clinician's message and 'I have read this'; confirming tells the server", async () => {
    const { w, again } = await open("care", lea({ instruction }));
    expect(screen.getByText("Toute la journée, retiré la nuit, depuis le 12 déc. 2026.")).toBeTruthy();
    expect(screen.getByText("On passe à toute la journée.")).toBeTruthy();
    await fireEvent.press(screen.getByTestId("ack"));
    expect(w.calls).toEqual(["acknowledge"]);
    await again();
    expect(screen.queryByTestId("ack")).toBeNull();
    expect(screen.getByText("Lu. Votre clinicien le voit.")).toBeTruthy();
  });

  test("rule 3: the family can read the plan but nothing here changes it", async () => {
    await open("care", lea());
    expect(screen.getByText("Seul votre clinicien peut modifier le plan. Lynxi ne le change jamais de lui-même.")).toBeTruthy();
    expect(screen.getByText("Changer le cache matin et soir.")).toBeTruthy();
  });

  test("rule 3: the app has no call that changes a plan; these are all the things it can ask of the server", () => {
    expect(Object.keys(server).sort()).toEqual(["acknowledge", "child", "hardDay", "openGift", "removeSession", "setReminder", "setTreat", "sync"]);
  });

  test("a family that joined by invitation has no reminder yet and can turn one on", async () => {
    const { deps } = await open("care", lea({ reminder: null }));
    const set = jest.fn(async () => {});
    deps.api.setReminder = set;
    await fireEvent(screen.getByTestId("reminder"), "valueChange", true);
    expect(set).toHaveBeenCalledWith("child-1", true, "08:00:00");
  });

  test("a failed action says what happened: no connection, or the server's refusal", async () => {
    const { w } = await open("care", lea({ instruction }));
    w.online = false;
    await fireEvent.press(screen.getByTestId("ack"));
    expect(await screen.findByText("Pas de connexion. Réessayez quand le téléphone est en ligne.")).toBeTruthy();
  });

  test("when consolidation starts, the parent is told the patch stops and which filter takes over", async () => {
    await open("care", lea({ phase: "Consolidation", prescription: null, consolidation: { filter: "PressOn", startDate: "2026-12-10" }, instruction: { ...instruction, kind: "ConsolidationStart", regime: null, filter: "PressOn", message: null } }));
    expect(screen.getByText("Phase de consolidation, depuis le 12 déc. 2026.")).toBeTruthy();
    expect(screen.getByText("Le filtre Press-On sur les lunettes")).toBeTruthy();
    expect(screen.queryByText("Prescription en cours")).toBeNull();
  });
});

test("both languages have a sentence for every key, and none is empty", () => {
  expect(Object.keys(en).sort()).toEqual(Object.keys(fr).sort());
  for (const [key, value] of [...Object.entries(fr), ...Object.entries(en)]) expect(`${key}=${value.trim()}`).not.toBe(`${key}=`);
});
