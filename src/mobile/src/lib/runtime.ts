// src/mobile/src/lib/runtime.ts
// The one session and the one store of the running app, wired to the real phone and the real server.
import * as Crypto from "expo-crypto";
import { Session } from "./auth";
import { currentLang, translator } from "./i18n";
import { phoneNotifier } from "./notifications";
import { server } from "./server";
import { authConfig } from "./signin";
import { phoneStorage, secretStorage } from "./storage";
import { Store } from "./store";

export const clock = () => new Date();

const ended = new Set<() => void>();

/** Calls back when Keycloak says the sign-in is over (for example after weeks without use). */
export function onSessionEnded(listener: () => void): () => void {
  ended.add(listener);
  return () => void ended.delete(listener);
}

export const session = new Session(authConfig, secretStorage, () => ended.forEach((listener) => listener()));

/** Notification wording is read when the notification is booked, in the language chosen at that moment. */
function notificationText() {
  const t = translator(currentLang());
  return { alarmTitle: t("notify.alarm.title"), alarmBody: t("notify.alarm.body"), reminderTitle: t("notify.reminder.title"), reminderBody: t("notify.reminder.body") };
}

export const store = new Store({ api: server, storage: phoneStorage, notifier: phoneNotifier(notificationText), now: clock, newId: () => Crypto.randomUUID() });
