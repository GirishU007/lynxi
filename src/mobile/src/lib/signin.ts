// src/mobile/src/lib/signin.ts
// Opens Keycloak's page. On a phone it is the system's sign-in sheet; in a browser (development) the page itself goes there and comes back.
import * as Crypto from "expo-crypto";
import * as WebBrowser from "expo-web-browser";
import { Platform } from "react-native";
import { type AuthConfig, base64Url, bytesToBase64Url, readCallback, type Session, signInUrl } from "./auth";
import { AUTH_CLIENT, AUTH_URL } from "./config";

export const authConfig: AuthConfig = {
  authUrl: AUTH_URL,
  client: AUTH_CLIENT,
  redirect: Platform.OS === "web" && typeof window !== "undefined" ? `${window.location.origin}/` : "lynxi://auth",
};

const PENDING = "lynxi.signin";

async function attempt(): Promise<{ verifier: string; challenge: string; state: string }> {
  const verifier = bytesToBase64Url(Crypto.getRandomBytes(32));
  const digest = await Crypto.digestStringAsync(Crypto.CryptoDigestAlgorithm.SHA256, verifier, { encoding: Crypto.CryptoEncoding.BASE64 });
  return { verifier, challenge: base64Url(digest), state: bytesToBase64Url(Crypto.getRandomBytes(16)) };
}

/** Returns true once signed in, false when the parent closed the page. In a browser the page leaves, so it never returns. */
export async function signIn(session: Session, lang: string): Promise<boolean> {
  const { verifier, challenge, state } = await attempt();
  const url = signInUrl(authConfig, challenge, state, lang, await session.leftBefore());
  if (Platform.OS === "web") {
    window.sessionStorage.setItem(PENDING, JSON.stringify({ verifier, state }));
    window.location.assign(url);
    return new Promise<boolean>(() => {});
  }
  const result = await WebBrowser.openAuthSessionAsync(url, authConfig.redirect);
  if (result.type !== "success") return false;
  const code = readCallback(result.url, state);
  if (!code) return false;
  await session.complete(code, verifier);
  return true;
}

/** Browser only: finishes a sign-in when the page has just come back from Keycloak. */
export async function finishWebSignIn(session: Session): Promise<void> {
  if (Platform.OS !== "web" || typeof window === "undefined") return;
  const pending = window.sessionStorage.getItem(PENDING);
  if (!pending || !window.location.search.includes("code=")) return;
  window.sessionStorage.removeItem(PENDING);
  const { verifier, state } = JSON.parse(pending) as { verifier: string; state: string };
  const code = readCallback(window.location.href, state);
  window.history.replaceState(null, "", window.location.pathname);
  if (code) await session.complete(code, verifier);
}
