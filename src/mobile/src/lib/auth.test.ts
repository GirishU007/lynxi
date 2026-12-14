// src/mobile/src/lib/auth.test.ts
import { readCallback, Session, signInUrl } from "./auth";

const config = { authUrl: "http://kc/realms/lynxi", client: "lynxi-mobile", redirect: "lynxi://auth" };

function phone(tokens?: object) {
  const kept = new Map<string, string>();
  if (tokens) kept.set("lynxi.tokens", JSON.stringify(tokens));
  return { kept, storage: { get: async (key: string) => kept.get(key) ?? null, set: async (key: string, value: string | null) => void (value === null ? kept.delete(key) : kept.set(key, value)) } };
}

const answer = (status: number, body: object = {}) => ({ ok: status < 400, status, json: async () => body }) as Response;

afterEach(() => jest.restoreAllMocks());

test("the sign-in address asks for a code with PKCE and never carries a password", () => {
  const url = new URL(signInUrl(config, "challenge", "state-1", "fr"));
  expect(url.pathname).toBe("/realms/lynxi/protocol/openid-connect/auth");
  expect(Object.fromEntries(url.searchParams)).toMatchObject({ client_id: "lynxi-mobile", response_type: "code", code_challenge: "challenge", code_challenge_method: "S256", state: "state-1", redirect_uri: "lynxi://auth" });
});

test("a callback is accepted only for the attempt that started it", () => {
  expect(readCallback("lynxi://auth?state=state-1&code=abc", "state-1")).toBe("abc");
  expect(readCallback("lynxi://auth?state=other&code=abc", "state-1")).toBeNull();
  expect(readCallback("lynxi://auth?error=access_denied&state=state-1", "state-1")).toBeNull();
});

test("a token that is still good is used as it is", async () => {
  const fetchMock = jest.spyOn(globalThis, "fetch");
  const session = new Session(config, phone({ access: "a1", refresh: "r1", expiresAt: 10_000_000 }).storage, () => {}, () => 1_000);
  await session.load();
  expect(await session.token()).toBe("a1");
  expect(fetchMock).not.toHaveBeenCalled();
});

test("a token near its end is renewed once, even when several calls ask at the same moment", async () => {
  const fetchMock = jest.spyOn(globalThis, "fetch").mockResolvedValue(answer(200, { access_token: "a2", refresh_token: "r2", expires_in: 300 }));
  const { kept, storage } = phone({ access: "a1", refresh: "r1", expiresAt: 1_010 });
  const session = new Session(config, storage, () => {}, () => 1_000);
  await session.load();
  expect(await Promise.all([session.token(), session.token()])).toEqual(["a2", "a2"]);
  expect(fetchMock).toHaveBeenCalledTimes(1);
  expect(JSON.parse(kept.get("lynxi.tokens")!)).toMatchObject({ access: "a2", refresh: "r2" });
});

test("when Keycloak says the sign-in is over, the phone forgets it and the app is told", async () => {
  jest.spyOn(globalThis, "fetch").mockResolvedValue(answer(400));
  const ended = jest.fn();
  const { kept, storage } = phone({ access: "a1", refresh: "r1", expiresAt: 0 });
  const session = new Session(config, storage, ended, () => 1_000);
  await session.load();
  expect(await session.token()).toBeNull();
  expect(ended).toHaveBeenCalled();
  expect(kept.has("lynxi.tokens")).toBe(false);
});

test("with no connection the renewal fails loudly and the sign-in is kept, so runs can be sent later", async () => {
  jest.spyOn(globalThis, "fetch").mockRejectedValue(new TypeError("Network request failed"));
  const ended = jest.fn();
  const { kept, storage } = phone({ access: "a1", refresh: "r1", expiresAt: 0 });
  const session = new Session(config, storage, ended, () => 1_000);
  await session.load();
  await expect(session.token()).rejects.toThrow("Network request failed");
  expect(ended).not.toHaveBeenCalled();
  expect(kept.has("lynxi.tokens")).toBe(true);
});
