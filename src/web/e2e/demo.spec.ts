// src/web/e2e/demo.spec.ts
// Phase 3 exit test: Dr Vasseur signs in, changes Léa's regime, and "Seen by the family" appears by itself
// once the parent confirms (here through an API call made as the parent). Run in French and in English.
import { expect, test, type APIRequestContext } from "@playwright/test";

const PASSWORD = process.env.LYNXI_DEMO_PASSWORD ?? "";
const API = process.env.LYNXI_API_URL ?? "http://localhost:5080";
const AUTH = process.env.LYNXI_AUTH_URL ?? "http://localhost:8180/realms/lynxi";

const words = {
  fr: { list: "Enfants en traitement", change: "Changer le rythme", message: "Message à la famille", save: "Enregistrer et prévenir la famille", pending: /pas encore vu/, seen: "Vu par la famille", history: /Rythme changé/, control: "Enregistrer un contrôle", saveControl: "Enregistrer le contrôle", needAcuity: /acuité visuelle/, cancel: "Annuler" },
  en: { list: "Children in treatment", change: "Change regime", message: "Message to the family", save: "Save and notify family", pending: /not yet seen/, seen: "Seen by the family", history: /Regime changed/, control: "Record control", saveControl: "Save control", needAcuity: /visual acuity/, cancel: "Cancel" },
} as const;

/** A token for a demo parent, from the local-only client that allows a password sign-in. */
async function parentToken(request: APIRequestContext): Promise<string> {
  const response = await request.post(`${AUTH}/protocol/openid-connect/token`, { form: { grant_type: "password", client_id: "lynxi-dev", username: "camille.martin@lynxi.example", password: PASSWORD } });
  expect(response.ok(), "Keycloak should sign the demo parent in").toBeTruthy();
  return ((await response.json()) as { access_token: string }).access_token;
}

for (const lang of ["fr", "en"] as const) {
  test(`demo path in ${lang}: regime change, then the family's confirmation arrives live`, async ({ page, request }) => {
    test.skip(!PASSWORD, "Set LYNXI_DEMO_PASSWORD to the password given to New-DemoUsers.ps1 -DevClient.");
    const w = words[lang];

    await page.goto("/");
    await page.locator("#username").fill("claire.vasseur@lynxi.example");
    await page.locator("#password").fill(PASSWORD);
    await page.locator("#kc-login").click();

    await expect(page.getByRole("heading", { name: words.fr.list })).toBeVisible(); // French is the default
    if (lang === "en") await page.getByLabel("Langue").selectOption("en");
    await expect(page.getByRole("heading", { name: w.list })).toBeVisible();
    await expect(page.locator("tbody tr")).toHaveCount(8);

    await page.getByRole("row", { name: /Léa Martin/ }).click();
    await expect(page.getByRole("heading", { name: /Léa Martin/ })).toBeVisible();
    const childId = page.url().split("/children/")[1]!;

    // A control cannot be saved without an acuity.
    await page.getByRole("button", { name: w.control }).click();
    await page.getByRole("button", { name: w.saveControl }).click();
    await expect(page.getByRole("dialog").getByRole("alert")).toHaveText(w.needAcuity);
    await page.getByRole("button", { name: w.cancel }).click();

    await page.getByRole("button", { name: w.change }).click();
    const regime = page.getByRole("dialog").locator("select").first();
    await regime.selectOption(await regime.locator("option:not([disabled])").nth(1).getAttribute("value")); // any regime but the current one
    await page.getByLabel(w.message).fill(lang === "fr" ? "Essai Playwright." : "Playwright run.");
    await page.getByRole("button", { name: w.save }).click();
    const notified = page.getByTestId("family-notified");
    await expect(notified).toHaveText(w.pending);
    await expect(page.getByText(w.history).first()).toBeVisible();

    // The parent taps "I have read this" in the app. No reload: the page learns of it over the live connection.
    const acknowledged = await request.post(`${API}/api/children/${childId}/instructions/current/acknowledge`, { headers: { Authorization: `Bearer ${await parentToken(request)}` } });
    expect(acknowledged.ok(), `acknowledge answered ${acknowledged.status()}`).toBeTruthy();
    await expect(notified).toHaveText(w.seen, { timeout: 15_000 });
  });
}

test("a parent's account is turned away from the dashboard", async ({ page }) => {
  test.skip(!PASSWORD, "Set LYNXI_DEMO_PASSWORD to the password given to New-DemoUsers.ps1 -DevClient.");
  await page.goto("/");
  await page.locator("#username").fill("camille.martin@lynxi.example");
  await page.locator("#password").fill(PASSWORD);
  await page.locator("#kc-login").click();
  await expect(page.getByRole("heading", { name: "Ce compte n'est pas un compte clinicien" })).toBeVisible();
  await expect(page.locator("table")).toHaveCount(0);
});
