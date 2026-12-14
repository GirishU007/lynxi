// src/mobile/src/lib/server.ts
// The server as the store needs it, built on the generated client. Nothing else in the app calls the API directly.
import {
  acknowledgeInstruction,
  ApiError,
  deleteSession,
  getMyChild,
  openGift,
  type GiftResponse,
  type HardDayResponse,
  type ParentTodayDto,
  reportHardDay,
  setReminder,
  setTreat,
  syncSessions,
  type SyncSessionsResponse,
} from "@lynxi/api-client";
import type { Api } from "./store";

// The client throws on any refusal, so a returned answer is always the success shape.
export const server: Api = {
  async child() {
    try {
      return (await getMyChild()).data as ParentTodayDto;
    } catch (error) {
      // Signed in, but no child is linked to this sign-in yet: the app asks for the clinic's invitation.
      if (error instanceof ApiError && (error.status === 404 || error.status === 403)) return null;
      throw error;
    }
  },
  sync: async (childId, sessions) =>
    (await syncSessions(childId, { sessions: sessions.map(({ id, startedAt, stoppedAt, activity }) => ({ id, startedAt, stoppedAt, activity })) })).data as SyncSessionsResponse,
  removeSession: async (childId, sessionId) => void (await deleteSession(childId, sessionId)),
  hardDay: async (childId, reason, note) => (await reportHardDay(childId, { reason, note })).data as HardDayResponse,
  openGift: async (childId) => (await openGift(childId)).data as GiftResponse,
  acknowledge: async (childId) => void (await acknowledgeInstruction(childId)),
  setTreat: async (childId, treat) => void (await setTreat(childId, { treat })),
  setReminder: async (childId, enabled, atTime) => void (await setReminder(childId, { enabled, atTime })),
};
