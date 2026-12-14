// src/mobile/App.tsx
// Start-up: language, the remembered sign-in, then the child's day.
import { configureApi, registerDevice } from "@lynxi/api-client";
import { StatusBar } from "expo-status-bar";
import { useEffect, useState } from "react";
import { AppState, Platform, StyleSheet } from "react-native";
import { SafeAreaProvider, SafeAreaView } from "react-native-safe-area-context";
import { colour } from "./src/components/theme";
import { useStoreState } from "./src/lib/app";
import { API_URL } from "./src/lib/config";
import { currentLang, LanguageProvider } from "./src/lib/i18n";
import { onPush, pushToken } from "./src/lib/notifications";
import { clock, onSessionEnded, session, store } from "./src/lib/runtime";
import { finishWebSignIn, signIn } from "./src/lib/signin";
import { phoneStorage } from "./src/lib/storage";
import { Invite, SignIn, Waiting } from "./src/screens/Welcome";
import { Tabs } from "./src/Tabs";

configureApi({ baseUrl: API_URL, getToken: session.token });

export default function App() {
  return (
    <SafeAreaProvider>
      <LanguageProvider storage={phoneStorage}>
        <SafeAreaView style={styles.app}>
          <StatusBar style="dark" />
          <Root />
        </SafeAreaView>
      </LanguageProvider>
    </SafeAreaProvider>
  );
}

function Root() {
  // null: still reading the keychain.
  const [signedIn, setSignedIn] = useState<boolean | null>(null);
  const [failed, setFailed] = useState(false);
  const state = useStoreState(store);

  useEffect(() => {
    void (async () => {
      try {
        await finishWebSignIn(session);
      } catch {
        setFailed(true);
      }
      setSignedIn(await session.load());
    })();
    return onSessionEnded(() => {
      void store.signedOut();
      setSignedIn(false);
    });
  }, []);

  useEffect(() => {
    if (!signedIn) return;
    void store.start();
    // Coming back to the app is the moment a connection has most likely returned.
    const back = AppState.addEventListener("change", (next) => {
      if (next === "active") void store.refresh();
    });
    const push = onPush(() => void store.refresh());
    return () => {
      back.remove();
      push();
    };
  }, [signedIn]);

  // Tell the server where to push "new instruction" to, once a child is linked. Skipped where push is not available.
  const linked = state.stage === "ready" && !state.offline;
  useEffect(() => {
    if (!linked) return;
    void pushToken().then((token) => {
      if (token) registerDevice({ token, platform: Platform.OS, language: currentLang() }).catch(() => {});
    });
  }, [linked]);

  const signOut = () => {
    void (async () => {
      await session.signOut();
      await store.signedOut();
      setSignedIn(false);
    })();
  };

  const start = () => {
    setFailed(false);
    signIn(session, currentLang())
      .then((ok) => (ok ? setSignedIn(true) : setFailed(true)))
      .catch(() => setFailed(true));
  };

  if (signedIn === null) return <Waiting failed={false} onRetry={() => {}} onSignOut={signOut} />;
  if (!signedIn) return <SignIn onSignIn={start} failed={failed} />;
  if (state.stage === "invite") return <Invite onLinked={() => void store.refresh()} onSignOut={signOut} />;
  if (state.stage === "ready") return <Tabs store={store} clock={clock} signOut={signOut} />;
  return <Waiting failed={state.stage === "failed"} onRetry={() => void store.refresh()} onSignOut={signOut} />;
}

const styles = StyleSheet.create({ app: { flex: 1, backgroundColor: colour.bg } });
