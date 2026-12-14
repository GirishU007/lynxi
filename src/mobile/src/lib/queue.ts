// src/mobile/src/lib/queue.ts
// Finished timer runs wait here until the server has them. Patching happens without a connection, so a run is written to
// the phone first and sent when a connection returns. Each run keeps the id made on the phone, so sending twice is safe.
import { ApiError, type ParentTodayDto, type RefusedSession, type SyncSessionsResponse } from "@lynxi/api-client";
import { MAX_SESSION_MS } from "./timer";

export type QueuedSession = { id: string; childId: string; startedAt: string; stoppedAt: string; activity: string | null };

/** A run the server would not keep. "NotSent" is the phone's own code for a run the server could not read at all. */
export type Refusal = { id: string; reason: RefusedSession["reason"] | "NotSent" };

/**
 * Builds the run to keep. Decision: a run is capped at 24 hours, counted from its start.
 * Null when the stop is not after the start (the phone's clock was moved back): there is nothing to measure, and the
 * server would refuse the whole request because of it.
 */
export function finishedSession(id: string, childId: string, startedAt: Date, stoppedAt: Date, activity: string | null): QueuedSession | null {
  if (stoppedAt <= startedAt) return null;
  const cap = new Date(startedAt.getTime() + MAX_SESSION_MS);
  const end = stoppedAt > cap ? cap : stoppedAt;
  return { id, childId, startedAt: startedAt.toISOString(), stoppedAt: end.toISOString(), activity };
}

export type Send = (childId: string, sessions: QueuedSession[]) => Promise<SyncSessionsResponse>;

export type FlushResult = { left: QueuedSession[]; refused: Refusal[]; today: ParentTodayDto | null };

/** The server reads at most 200 runs in one request; the phone stays well under. */
const BATCH = 100;

const unreadable = (error: unknown) => error instanceof ApiError && (error.status === 400 || error.status === 404);

/**
 * Sends one child's waiting runs. A run leaves the queue once the server has answered about it, saved or refused.
 * With no connection, a server fault or an expired sign-in, everything stays for the next try.
 * When the server cannot read a request, the runs are sent again one at a time, so one bad run never takes the others with it.
 */
export async function flush(childId: string, runs: QueuedSession[], send: Send): Promise<FlushResult> {
  const result: FlushResult = { left: [], refused: [], today: null };
  const attempt = async (batch: QueuedSession[]): Promise<void> => {
    try {
      const answer = await send(childId, batch);
      result.refused.push(...answer.refused);
      result.today = answer.today;
    } catch (error) {
      if (!unreadable(error)) result.left.push(...batch);
      else if (batch.length === 1) result.refused.push({ id: batch[0]!.id, reason: "NotSent" });
      else for (const run of batch) await attempt([run]);
    }
  };
  for (let i = 0; i < runs.length; i += BATCH) await attempt(runs.slice(i, i + BATCH));
  return result;
}
