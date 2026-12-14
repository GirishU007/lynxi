// src/web/src/lib/auth.tsx
// Sign-in through Keycloak with the authorisation-code flow and PKCE (ADR 0004). The token stays in this browser tab's session storage.
"use client";

import { configureApi, me as fetchMe, type MeResponse } from "@lynxi/api-client";
import { useQuery } from "@tanstack/react-query";
import { UserManager, WebStorageStateStore } from "oidc-client-ts";
import { usePathname, useRouter } from "next/navigation";
import { createContext, useContext, useEffect, useState, type ReactNode } from "react";
import { API_URL, AUTH_CLIENT, AUTH_URL } from "./config";
import { useI18n } from "./i18n";
import { errorKey } from "./text";

export const CALLBACK_PATH = "/auth/callback";

let manager: UserManager | undefined;

/** The one sign-in manager of this tab. Browser only. */
export function auth(): UserManager {
  manager ??= new UserManager({
    authority: AUTH_URL,
    client_id: AUTH_CLIENT,
    redirect_uri: window.location.origin + CALLBACK_PATH,
    post_logout_redirect_uri: window.location.origin + "/",
    response_type: "code",
    scope: "openid profile",
    automaticSilentRenew: true,
    userStore: new WebStorageStateStore({ store: window.sessionStorage }),
  });
  return manager;
}

/** A token that is still good, or null. Used for API calls and for the live-update connection. */
export async function accessToken(): Promise<string | null> {
  const user = await auth().getUser();
  return user && !user.expired ? user.access_token : null;
}

type Session = { me: MeResponse; signOut: () => void };
const Context = createContext<Session | null>(null);

/** The signed-in clinician. Throws when used outside the signed-in part of the site. */
export function useSession(): Session {
  const session = useContext(Context);
  if (!session) throw new Error("useSession needs a signed-in clinician above it.");
  return session;
}

/** Sends anyone without a session to Keycloak, then shows the site only to a clinician the API recognises. */
export function SignedIn({ children }: { children: ReactNode }) {
  const { t } = useI18n();
  const pathname = usePathname();
  const [ready, setReady] = useState(false);

  useEffect(() => {
    if (pathname === CALLBACK_PATH) return;
    configureApi({ baseUrl: API_URL, getToken: accessToken });
    let cancelled = false;
    void accessToken().then((token) => {
      if (cancelled) return;
      if (token) setReady(true);
      else void auth().signinRedirect({ state: window.location.pathname + window.location.search });
    });
    const expired = () => void auth().signinRedirect({ state: window.location.pathname });
    auth().events.addAccessTokenExpired(expired);
    return () => {
      cancelled = true;
      auth().events.removeAccessTokenExpired(expired);
    };
  }, [pathname]);

  const query = useQuery({ queryKey: ["me"], queryFn: async () => (await fetchMe()).data as MeResponse, enabled: ready, staleTime: 5 * 60_000 }); // "today" comes with it, so a tab left open overnight catches up
  const signOut = () => void auth().signoutRedirect();

  if (pathname === CALLBACK_PATH) return <>{children}</>;
  if (query.isError)
    return (
      <div className="gate">
        <p role="alert">{t(errorKey(query.error))}</p>
        <button className="btn primary" onClick={() => void query.refetch()}>
          {t("auth.retry")}
        </button>
      </div>
    );
  if (!query.data) return <p className="gate">{t("auth.signingIn")}</p>;
  if (query.data.kind !== "Clinician")
    return (
      <div className="gate">
        <h1>{t("auth.notClinician.title")}</h1>
        <p>{t("auth.notClinician.body")}</p>
        <button className="btn primary" onClick={signOut}>
          {t("nav.signOut")}
        </button>
      </div>
    );
  return <Context.Provider value={{ me: query.data, signOut }}>{children}</Context.Provider>;
}

/** Only a path inside this site: "//host" and "/\\host" would leave it. */
export const safePath = (state: unknown) => (typeof state === "string" && /^\/(?![/\\])/.test(state) ? state : "/");

/** The page Keycloak returns to: finishes the sign-in and goes back to where the clinician was heading. */
export function SignInCallback() {
  const { t } = useI18n();
  const router = useRouter();
  const [failed, setFailed] = useState(false);
  useEffect(() => {
    auth()
      .signinRedirectCallback()
      .then((user) => router.replace(safePath(user.state)))
      .catch(() => auth().getUser().then((user) => (user && !user.expired ? router.replace("/") : setFailed(true))));
  }, [router]);
  if (!failed) return <p className="gate">{t("auth.signingIn")}</p>;
  return (
    <div className="gate">
      <p role="alert">{t("auth.failed")}</p>
      <button className="btn primary" onClick={() => void auth().signinRedirect()}>
        {t("auth.retry")}
      </button>
    </div>
  );
}
