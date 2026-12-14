// src/mobile/src/lib/alarm.ts
// Which notifications to book for the end-of-time alarm on a locked phone.
// Rule (SME Q15, N23): the alarm sounds until the parent stops the timer. With the app open it does exactly that.
// A locked phone only lets an app post notifications, so the closest it allows is a run of them.

/** Decision (Girish, 14 Dec 2026): on a locked phone the alarm repeats every 30 seconds for 10 minutes. */
export const ALARM_REPEAT_SECONDS = 30;
export const ALARM_REPEAT_MINUTES = 10;

/** The moments to notify: the alarm itself, then every 30 seconds for 10 minutes. Moments already past are left out. */
export function alarmTimes(alarm: Date, now: Date): Date[] {
  const count = (ALARM_REPEAT_MINUTES * 60) / ALARM_REPEAT_SECONDS;
  const times: Date[] = [];
  for (let i = 0; i < count; i++) {
    const at = new Date(alarm.getTime() + i * ALARM_REPEAT_SECONDS * 1000);
    if (at > now) times.push(at);
  }
  return times;
}

/** "08:30" as hour and minute; null when the text is not a time of day. */
export function parseTimeOfDay(text: string): { hour: number; minute: number } | null {
  const match = /^(\d{1,2}):(\d{2})/.exec(text);
  if (!match) return null;
  const hour = Number(match[1]);
  const minute = Number(match[2]);
  return hour < 24 && minute < 60 ? { hour, minute } : null;
}
