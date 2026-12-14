// src/mobile/src/lib/i18n.tsx
import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import { en } from "./en";
import { fr, type Key } from "./fr";
import type { Storage } from "./store";

export type Lang = "fr" | "en";
export type Vars = Record<string, string | number>;
/** Turns a key and its values into the sentence in the current language. */
export type T = (key: Key, vars?: Vars) => string;

const words: Record<Lang, Record<Key, string>> = { fr, en };
const STORE = "lynxi.lang";

let chosen: Lang = "fr";
/** The language in use, for code that runs outside a screen (notification wording). */
export const currentLang = (): Lang => chosen;

/** Builds the translator for one language. An unknown key shows the key itself, so a gap is visible on screen. */
export function translator(lang: Lang): T {
  return (key, vars) => (words[lang][key] ?? key).replace(/\{(\w+)\}/g, (whole, name: string) => (vars && name in vars ? String(vars[name]) : whole));
}

/** For a key built from an API code, for example "regime." + code. Falls back when the code is new to this build. */
export function codeKey(prefix: string, code: string | null | undefined, fallback: Key): Key {
  const key = `${prefix}.${code}`;
  return key in fr ? (key as Key) : fallback;
}

const Context = createContext<{ lang: Lang; t: T; setLang: (lang: Lang) => void }>({ lang: "fr", t: translator("fr"), setLang: () => {} });

/** French unless the parent chose English on this phone (Decision: French by default). */
export function LanguageProvider({ children, storage, initial = "fr" }: { children: ReactNode; storage?: Storage; initial?: Lang }) {
  const [lang, setCurrent] = useState<Lang>(initial);
  useEffect(() => {
    void storage?.get(STORE).then((stored) => {
      if (stored === "fr" || stored === "en") setCurrent(stored);
    });
  }, [storage]);
  const setLang = useCallback(
    (next: Lang) => {
      setCurrent(next);
      void storage?.set(STORE, next);
    },
    [storage],
  );
  useEffect(() => {
    chosen = lang;
  }, [lang]);
  const value = useMemo(() => ({ lang, t: translator(lang), setLang }), [lang, setLang]);
  return <Context.Provider value={value}>{children}</Context.Provider>;
}

export const useI18n = () => useContext(Context);
