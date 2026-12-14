// src/web/src/lib/i18n.tsx
"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useSyncExternalStore, type ReactNode } from "react";
import { en } from "./en";
import { fr, type Key } from "./fr";

export type Lang = "fr" | "en";
export type Vars = Record<string, string | number>;
/** Turns a key and its values into the sentence in the current language. */
export type T = (key: Key, vars?: Vars) => string;

const words: Record<Lang, Record<Key, string>> = { fr, en };
const STORE = "lynxi.lang";
const listeners = new Set<() => void>();

/** Builds the translator for one language. An unknown key shows the key itself, so a gap is visible on screen. */
export function translator(lang: Lang): T {
  return (key, vars) => (words[lang][key] ?? key).replace(/\{(\w+)\}/g, (whole, name: string) => (vars && name in vars ? String(vars[name]) : whole));
}

/** For a key built from an API code, for example "status." + code. Falls back when the code is new to this build. */
export function codeKey(prefix: string, code: string | null | undefined, fallback: Key): Key {
  const key = `${prefix}.${code}`;
  return key in fr ? (key as Key) : fallback;
}

const Context = createContext<{ lang: Lang; t: T; setLang: (lang: Lang) => void }>({ lang: "fr", t: translator("fr"), setLang: () => {} });

export function LanguageProvider({ children, initial = "fr" }: { children: ReactNode; initial?: Lang }) {
  // The choice lives in the browser's storage, so it survives a reload and the trip through the sign-in page.
  const lang = useSyncExternalStore(
    (changed) => {
      listeners.add(changed);
      return () => void listeners.delete(changed);
    },
    () => {
      const stored = window.localStorage.getItem(STORE);
      return stored === "fr" || stored === "en" ? stored : initial;
    },
    () => initial,
  );
  useEffect(() => {
    document.documentElement.lang = lang;
  }, [lang]);
  const setLang = useCallback((next: Lang) => {
    window.localStorage.setItem(STORE, next);
    listeners.forEach((changed) => changed());
  }, []);
  const value = useMemo(() => ({ lang, t: translator(lang), setLang }), [lang, setLang]);
  return <Context.Provider value={value}>{children}</Context.Provider>;
}

export const useI18n = () => useContext(Context);
