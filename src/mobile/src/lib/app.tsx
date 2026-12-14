// src/mobile/src/lib/app.tsx
// What every screen can reach: the store, its current state, the clock, and how to change tab.
import { createContext, useContext, useEffect, useState, useSyncExternalStore } from "react";
import type { Key } from "./fr";
import { failure, type State, type Store } from "./store";

export type Tab = "today" | "rewards" | "progress" | "care";

export type AppValue = { store: Store; state: State; now: Date; go: (tab: Tab) => void; signOut: () => void };

export const AppContext = createContext<AppValue | null>(null);

export function useApp(): AppValue {
  const value = useContext(AppContext);
  if (!value) throw new Error("useApp needs the app above it.");
  return value;
}

export function useStoreState(store: Store): State {
  return useSyncExternalStore(store.subscribe, store.get, store.get);
}

/** The clock, re-read every second while something on screen is counting, and every half minute otherwise. */
export function useNow(read: () => Date, counting: boolean): Date {
  const [now, setNow] = useState(read);
  useEffect(() => {
    const timer = setInterval(() => setNow(read()), counting ? 1000 : 30_000);
    return () => clearInterval(timer);
  }, [read, counting]);
  return now;
}

/** The sentence for a failed action: the rule's own sentence when the server refused it, "no connection" only when no answer came. */
export function failureKey(error: unknown): Key {
  const what = failure(error);
  if (what.kind === "network") return "error.network";
  if (what.kind === "rule" && what.code === "InviteNotValid") return "error.InviteNotValid";
  if (what.kind === "rule" && what.code === "GiftNotAvailable") return "error.GiftNotAvailable";
  if (what.kind === "rule" && what.code === "SessionNotToday") return "error.SessionNotToday";
  return "error.generic";
}
