// src/web/src/lib/live.ts
// Live updates: the server says which child changed, by id only, and the dashboard reads that child again.
"use client";

import { HubConnectionBuilder, HubConnectionState, LogLevel } from "@microsoft/signalr";
import { useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { keys, refreshChild } from "./api";
import { accessToken } from "./auth";
import { API_URL } from "./config";

const RETRY_MS = 5_000;

/** Keeps one connection for as long as the clinician is signed in. Returns false while it is down, so the page can say so. */
export function useLiveUpdates(): boolean {
  const queries = useQueryClient();
  const [live, setLive] = useState(true);
  useEffect(() => {
    let over = false;
    let timer: ReturnType<typeof setTimeout> | undefined;
    const connection = new HubConnectionBuilder()
      .withUrl(`${API_URL}/hubs/dashboard`, { accessTokenFactory: async () => (await accessToken()) ?? "", withCredentials: false })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();
    connection.on("ChildUpdated", (childId: string) => refreshChild(queries, childId));
    connection.on("AlertRaised", () => void queries.invalidateQueries({ queryKey: keys.alerts }));

    // Anything may have changed while the dashboard was not listening, so every (re)connection reads everything again.
    const start = () => {
      if (over || connection.state !== HubConnectionState.Disconnected) return;
      connection
        .start()
        .then(() => {
          setLive(true);
          void queries.invalidateQueries();
        })
        .catch(() => {
          setLive(false);
          timer = setTimeout(start, RETRY_MS);
        });
    };
    connection.onreconnecting(() => setLive(false));
    connection.onreconnected(() => {
      setLive(true);
      void queries.invalidateQueries();
    });
    connection.onclose(() => {
      if (over) return;
      setLive(false); // the built-in retries gave up: keep trying for as long as the page is open
      timer = setTimeout(start, RETRY_MS);
    });
    start();
    return () => {
      over = true;
      clearTimeout(timer);
      void connection.stop();
    };
  }, [queries]);
  return live;
}
