// src/mobile/e2e/parent.spec.ts
// The parent demo path in a browser, against the local stack with freshly reset demo data:
//   docker compose -f infra/docker-compose.yml run --rm migrate --seed=always
// Sign-in goes through Keycloak's own page when LYNXI_DEMO_PASSWORD is set. Without it, the local Keycloak administrator
// opens the session for the demo parent (local stack only), so the test never needs or changes anyone's password.
import { expect, test, type Page } from "@playwright/test";

const PASSWORD = process.env.LYNXI_DEMO_PASSWORD ?? "";
const KEYCLOAK = process.env.LYNXI_KEYCLOAK_URL ?? "http://localhost:8180";
const ADMIN_PASSWORD = process.env.KEYCLOAK_ADMIN_PASSWORD ?? "lynxi-local-only";

async function signIn(page: Page, login: string): Promise<void> {
  if (!PASSWORD) {
    const request = page.context().request;
    const token = await request.post(`${KEYCLOAK}/realms/master/protocol/openid-connect/token`, { form: { grant_type: "password", client_id: "admin-cli", username: "admin", password: ADMIN_PASSWORD } });
    expect(token.ok(), "the local Keycloak administrator should sign in").toBeTruthy();
    const headers = { Authorization: `Bearer ${((await token.json()) as { access_token: string }).access_token}` };
    const users = await request.get(`${KEYCLOAK}/admin/realms/lynxi/users?exact=true&username=${encodeURIComponent(login)}`, { headers });
    const id = ((await users.json()) as { id: string }[])[0]?.id;
    expect(id, `demo user ${login} should exist: run New-DemoUsers.ps1 -DevClient`).toBeTruthy();
    expect((await request.post(`${KEYCLOAK}/admin/realms/lynxi/users/${id}/impersonation`, { headers })).ok()).toBeTruthy();
  }
  await page.goto("/");
  await page.getByRole("button", { name: "Se connecter" }).click();
  if (PASSWORD) {
    await page.locator("#username").fill(login);
    await page.locator("#password").fill(PASSWORD);
    await page.locator("#kc-login").click();
  }
}

test("Inès's mother times a session, sees it counted, and removes it (French, then English)", async ({ page }) => {
  await signIn(page, "sofia.roux@lynxi.example");

  await expect(page.getByRole("heading", { name: "Le cache de Inès" })).toBeVisible();
  await expect(page.getByText("6 heures par jour")).toBeVisible();
  await expect(page.getByTestId("ring-done")).toHaveText("0 min");
  // SME Q2: the drawn child shows which eye to cover.
  await expect(page.getByRole("img", { name: /Dessin d'un enfant avec un cache sur l'œil/ })).toBeVisible();

  await page.getByRole("button", { name: "Dessin", exact: true }).click();
  await page.getByRole("button", { name: "Commencer" }).click();
  await expect(page.getByTestId("clock")).toHaveText(/00:00:0[1-9]/);
  await page.getByRole("button", { name: "Arrêter et enregistrer" }).click();

  // A session is at least one whole minute, and the total updates at once (M2).
  await expect(page.getByTestId("ring-done")).toHaveText("1 min");
  await expect(page.getByText("Dessin", { exact: true }).last()).toBeVisible();
  await page.getByRole("button", { name: "Retirer" }).click();
  await expect(page.getByTestId("ring-done")).toHaveText("0 min");
  await expect(page.getByText("Rien d'enregistré pour l'instant.")).toBeVisible();

  await page.getByRole("tab", { name: /Progrès/ }).click();
  await expect(page.getByText("5 derniers jours")).toBeVisible();
  // Rule 4: nothing about visual acuity on the family's side.
  await expect(page.getByText(/\/10|acuité/i)).toHaveCount(0);

  await page.getByRole("tab", { name: /Suivi/ }).click();
  await expect(page.getByText("Prescription en cours")).toBeVisible();
  await page.getByRole("button", { name: "English" }).click();
  await expect(page.getByRole("heading", { name: "Care plan" })).toBeVisible();
  await expect(page.getByText("Only your clinician can change the patching plan. Lynxi never changes it on its own.")).toBeVisible();
  await page.getByRole("tab", { name: /Today/ }).click();
  await expect(page.getByRole("heading", { name: "Inès's patching" })).toBeVisible();
});

/** The hour in the practice's time zone: the server counts days there, wherever this machine is. */
const parisHour = () => Number(new Intl.DateTimeFormat("en-GB", { timeZone: "Europe/Paris", hour: "2-digit", hourCycle: "h23" }).format(new Date()));

test("a timer left running reaches the alarm on any tab; stopping it saves the day and opens the gift", async ({ page }) => {
  // Before 07:00 in Paris the six-hour run below started yesterday, so today's time is not complete and the gift stays shut.
  const sameDay = parisHour() >= 7;
  await signIn(page, "sofia.roux@lynxi.example");
  await expect(page.getByRole("heading", { name: "Le cache de Inès" })).toBeVisible();

  // The app was closed with the timer running since six hours and one minute: only the start is on the phone.
  await page.evaluate(() => {
    const child = JSON.parse(window.localStorage.getItem("lynxi.child")!) as { childId: string };
    const startedAt = new Date(Date.now() - (6 * 60 + 1) * 60_000).toISOString();
    window.localStorage.setItem("lynxi.timer", JSON.stringify({ startedAt, activity: null, childId: child.childId }));
  });
  await page.reload();

  await expect(page.getByTestId("alarm")).toContainText("C'est l'heure !");
  await expect(page.getByTestId("clock")).toHaveText(/06:0[12]:\d\d/);
  // The alarm belongs to the whole app: it is still there on another tab, and can be stopped from there.
  await page.getByRole("tab", { name: /Récompenses/ }).click();
  await expect(page.getByTestId("alarm")).toBeVisible();
  await page.getByTestId("alarm-stop").click();

  await expect(page.getByTestId("alarm")).toHaveCount(0);
  await page.getByRole("tab", { name: /Aujourd'hui/ }).click();
  await expect(page.getByText("En attente d'envoi")).toHaveCount(0);
  await expect(page.getByRole("button", { name: "Retirer" }).first()).toBeVisible();
  test.skip(!sameDay, "The gift part needs the whole run to fall on today in Paris; run again after 07:00 Paris time.");
  await expect(page.getByTestId("ring-done")).toHaveText(/6 h 0[12]/);
  await page.getByRole("button", { name: "Voir le cadeau" }).click();
  await page.getByRole("button", { name: "Ouvrir le cadeau" }).click();
  await expect(page.getByText("Nouvel autocollant !")).toBeVisible();
  await expect(page.getByText(/La récompense du jour/)).toBeVisible();
});

test("Adam's father reads the new instruction and confirms it", async ({ page }) => {
  await signIn(page, "karim.lefevre@lynxi.example");
  await expect(page.getByRole("heading", { name: "Le cache de Adam" })).toBeVisible();

  await page.getByTestId("instruction-banner").click();
  await expect(page.getByRole("heading", { name: "Nouvelle consigne" })).toBeVisible();
  await page.getByRole("button", { name: "J'ai lu" }).click();
  await expect(page.getByText("Lu. Votre clinicien le voit.")).toBeVisible();

  await page.getByRole("tab", { name: /Aujourd'hui/ }).click();
  await expect(page.getByTestId("instruction-banner")).toHaveCount(0);

  // Signing out forgets the child on this phone, and the next sign-in has to give the password again.
  await page.getByRole("tab", { name: /Suivi/ }).click();
  await page.getByRole("button", { name: "Se déconnecter" }).click();
  await expect(page.getByRole("button", { name: "Se connecter" })).toBeVisible();
  expect(await page.evaluate(() => window.localStorage.getItem("lynxi.child"))).toBeNull();
  expect(await page.evaluate(() => window.localStorage.getItem("lynxi.tokens"))).toBeNull();
  await page.getByRole("button", { name: "Se connecter" }).click();
  await expect(page.locator("#password")).toBeVisible();
});
