// src/mobile/src/lib/notifications.ts
// The phone's notifications. The alarm and the daily reminder are booked on the phone itself, so they fire with no
// connection (Decision, 13 Dec 2026). A new instruction arrives from the server as a push with no health detail in it.
import Constants from "expo-constants";
import * as Device from "expo-device";
import * as Notifications from "expo-notifications";
import { AndroidImportance, AndroidNotificationPriority, AndroidNotificationVisibility } from "expo-notifications";
import { Platform } from "react-native";
import { parseTimeOfDay } from "./alarm";
import type { Notifier } from "./store";

const ALARM = "lynxi-alarm-";
const REMINDER = "lynxi-reminder";
const SOUND = "alarm.wav";

export type NotificationText = () => { alarmTitle: string; alarmBody: string; reminderTitle: string; reminderBody: string };

const silent: Notifier = { bookAlarm: async () => {}, bookReminder: async () => {} };

let prepared: Promise<boolean> | null = null;

/** Asks once for permission and sets up Android's two channels. False when the parent said no. */
export function prepareNotifications(): Promise<boolean> {
  if (Platform.OS === "web") return Promise.resolve(false);
  prepared ??= (async () => {
    Notifications.setNotificationHandler({
      handleNotification: async (notification) => {
        // With the app open, the screen itself beeps and flashes; a banner on top would only be in the way.
        const alarm = notification.request.identifier.startsWith(ALARM);
        return { shouldShowBanner: !alarm, shouldShowList: !alarm, shouldPlaySound: !alarm, shouldSetBadge: false };
      },
    });
    if (Platform.OS === "android") {
      await Notifications.setNotificationChannelAsync("alarm", {
        name: "Alarm",
        importance: AndroidImportance.MAX,
        sound: SOUND,
        vibrationPattern: [0, 400, 200, 400],
        lockscreenVisibility: AndroidNotificationVisibility.PUBLIC,
        bypassDnd: false,
      });
      await Notifications.setNotificationChannelAsync("reminder", { name: "Reminder", importance: AndroidImportance.DEFAULT });
    }
    const current = await Notifications.getPermissionsAsync();
    const answer = current.granted ? current : await Notifications.requestPermissionsAsync();
    return answer.granted;
  })();
  // A "no" is not remembered: the parent may allow notifications in the phone's settings later.
  void prepared.then((granted) => {
    if (!granted) prepared = null;
  });
  return prepared;
}

/** The real notifier. In a browser it does nothing: a web page cannot book a notification for later. */
export function phoneNotifier(text: NotificationText): Notifier {
  if (Platform.OS === "web") return silent;
  return {
    async bookAlarm(times) {
      const booked = await Notifications.getAllScheduledNotificationsAsync();
      await Promise.all(booked.filter((n) => n.identifier.startsWith(ALARM)).map((n) => Notifications.cancelScheduledNotificationAsync(n.identifier)));
      if (times.length === 0) {
        // The timer was stopped: take the "time is up" lines already shown off the lock screen as well.
        const shown = await Notifications.getPresentedNotificationsAsync();
        await Promise.all(shown.filter((n) => n.request.identifier.startsWith(ALARM)).map((n) => Notifications.dismissNotificationAsync(n.request.identifier)));
        return;
      }
      if (!(await prepareNotifications())) return;
      const { alarmTitle, alarmBody } = text();
      await Promise.all(
        times.map((date, i) =>
          Notifications.scheduleNotificationAsync({
            identifier: `${ALARM}${i}`,
            content: { title: alarmTitle, body: alarmBody, sound: SOUND, interruptionLevel: "timeSensitive", priority: AndroidNotificationPriority.MAX },
            trigger: { type: Notifications.SchedulableTriggerInputTypes.DATE, date, channelId: "alarm" },
          }),
        ),
      );
    },
    async bookReminder(time) {
      await Notifications.cancelScheduledNotificationAsync(REMINDER);
      const at = time ? parseTimeOfDay(time) : null;
      if (!at || !(await prepareNotifications())) return;
      const { reminderTitle, reminderBody } = text();
      await Notifications.scheduleNotificationAsync({
        identifier: REMINDER,
        content: { title: reminderTitle, body: reminderBody },
        trigger: { type: Notifications.SchedulableTriggerInputTypes.DAILY, hour: at.hour, minute: at.minute, channelId: "reminder" },
      });
    },
  };
}

/**
 * The address the server pushes to, or null: push needs a real phone, the parent's permission and an Expo project id,
 * which exists only once the app is built through Expo's service (Phase 6).
 */
export async function pushToken(): Promise<string | null> {
  if (Platform.OS === "web" || !Device.isDevice) return null;
  const projectId = (Constants.expoConfig?.extra as { eas?: { projectId?: string } } | undefined)?.eas?.projectId;
  if (!projectId || !(await prepareNotifications())) return null;
  try {
    return (await Notifications.getExpoPushTokenAsync({ projectId })).data;
  } catch {
    return null;
  }
}

/** Calls back when a push arrives or is tapped, so the app reads the new instruction. */
export function onPush(received: () => void): () => void {
  if (Platform.OS === "web") return () => {};
  const a = Notifications.addNotificationReceivedListener((n) => {
    if (!n.request.identifier.startsWith(ALARM)) received();
  });
  const b = Notifications.addNotificationResponseReceivedListener(received);
  return () => {
    a.remove();
    b.remove();
  };
}
