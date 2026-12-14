// src/mobile/src/lib/auth.ts
// Sign-in through Keycloak with the authorisation-code flow and PKCE (ADR 0004). The app never sees the password:
// the parent types it on Keycloak's own page. The refresh token stays in the phone's keychain.
import type { Storage } from "./store";

export type Tokens = { access: string; refresh: string | null; expiresAt: number };

export type AuthConfig = { authUrl: string; client: string; redirect: string };

const base64Url = (base64: string) => base64.replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");

export function bytesToBase64Url(bytes: Uint8Array): string {
  let binary = "";
  bytes.forEach((byte) => (binary += String.fromCharCode(byte)));
  return base64Url(btoa(binary));
}

export { base64Url };

/** The address of Keycloak's sign-in page for one attempt. */
export function signInUrl(config: AuthConfig, challenge: string, state: string, lang: string, askAgain = false): string {
  const query = new URLSearchParams({
    client_id: config.client,
    redirect_uri: config.redirect,
    response_type: "code",
    // offline_access: the parent stays signed in between days, so the timer can send its runs without asking again.
    scope: "openid offline_access",
    code_challenge: challenge,
    code_challenge_method: "S256",
    state,
    ui_locales: lang,
  });
  // After a sign-out on this phone, Keycloak must ask for the password again and not reuse the browser's session.
  if (askAgain) query.set("prompt", "login");
  return `${config.authUrl}/protocol/openid-connect/auth?${query.toString()}`;
}

/** Reads the code from the address Keycloak sent the parent back to. Null when it is not the answer to this attempt. */
export function readCallback(url: string, state: string): string | null {
  const query = url.includes("?") ? url.slice(url.indexOf("?") + 1).split("#")[0]! : "";
  const params = new URLSearchParams(query);
  return params.get("state") === state ? params.get("code") : null;
}

type TokenAnswer = { access_token: string; refresh_token?: string; expires_in: number };

function toTokens(answer: TokenAnswer, now: number): Tokens {
  return { access: answer.access_token, refresh: answer.refresh_token ?? null, expiresAt: now + answer.expires_in * 1000 };
}

/** Thrown when Keycloak says the sign-in is over (as opposed to "cannot be reached"). */
export class SignedOutError extends Error {}

async function tokenRequest(config: AuthConfig, fields: Record<string, string>, now: number): Promise<Tokens> {
  const response = await fetch(`${config.authUrl}/protocol/openid-connect/token`, {
    method: "POST",
    headers: { "Content-Type": "application/x-www-form-urlencoded" },
    body: new URLSearchParams({ client_id: config.client, ...fields }).toString(),
  });
  if (response.status === 400 || response.status === 401) throw new SignedOutError();
  if (!response.ok) throw new Error(`Sign-in server answered ${response.status}`);
  return toTokens((await response.json()) as TokenAnswer, now);
}

const KEY = "lynxi.tokens";
const LEFT = "lynxi.signedout";
/** A token this close to its end is renewed before use. */
const MARGIN_MS = 30_000;

/** The signed-in parent on this phone. */
export class Session {
  private tokens: Tokens | null = null;
  private renewing: Promise<Tokens> | null = null;

  constructor(
    private readonly config: AuthConfig,
    private readonly storage: Storage,
    private readonly onSignedOut: () => void,
    private readonly now: () => number = Date.now,
  ) {}

  /** Reads the keychain. True when a sign-in is remembered. */
  async load(): Promise<boolean> {
    const text = await this.storage.get(KEY);
    try {
      this.tokens = text ? (JSON.parse(text) as Tokens) : null;
    } catch {
      this.tokens = null;
    }
    return this.tokens !== null;
  }

  /** True when someone signed out on this phone since the last sign-in. */
  async leftBefore(): Promise<boolean> {
    return (await this.storage.get(LEFT)) !== null;
  }

  /** Swaps the code from Keycloak for tokens. */
  async complete(code: string, verifier: string): Promise<void> {
    await this.keep(await tokenRequest(this.config, { grant_type: "authorization_code", code, code_verifier: verifier, redirect_uri: this.config.redirect }, this.now()));
    await this.storage.set(LEFT, null);
  }

  /**
   * A token that is still good, renewed when needed. Null when nobody is signed in.
   * With no connection the renewal fails and the call throws, which the caller treats as "offline".
   */
  token = async (): Promise<string | null> => {
    const tokens = this.tokens;
    if (!tokens) return null;
    if (tokens.expiresAt - MARGIN_MS > this.now()) return tokens.access;
    if (!tokens.refresh) return this.end();
    try {
      this.renewing ??= tokenRequest(this.config, { grant_type: "refresh_token", refresh_token: tokens.refresh }, this.now()).finally(() => {
        this.renewing = null;
      });
      const renewed = await this.renewing;
      await this.keep({ ...renewed, refresh: renewed.refresh ?? tokens.refresh });
      return renewed.access;
    } catch (error) {
      if (error instanceof SignedOutError) return this.end();
      throw error;
    }
  };

  /** Forgets the sign-in on this phone and tells Keycloak to end it. */
  async signOut(): Promise<void> {
    const refresh = this.tokens?.refresh;
    await this.keep(null);
    await this.storage.set(LEFT, "1");
    if (refresh) {
      try {
        await fetch(`${this.config.authUrl}/protocol/openid-connect/logout`, {
          method: "POST",
          headers: { "Content-Type": "application/x-www-form-urlencoded" },
          body: new URLSearchParams({ client_id: this.config.client, refresh_token: refresh }).toString(),
        });
      } catch {
        // Offline: the phone has forgotten the sign-in, which is what matters to the person holding it.
      }
    }
  }

  private async end(): Promise<null> {
    await this.keep(null);
    await this.storage.set(LEFT, "1");
    this.onSignedOut();
    return null;
  }

  private async keep(tokens: Tokens | null): Promise<void> {
    this.tokens = tokens;
    await this.storage.set(KEY, tokens ? JSON.stringify(tokens) : null);
  }
}
