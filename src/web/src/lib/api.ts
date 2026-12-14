// src/web/src/lib/api.ts
// Every read and write the dashboard makes, as React Query hooks over the generated client. Screens never call fetch themselves.
"use client";

import * as client from "@lynxi/api-client";
import type { AddNoteRequest, ChangeRegimeRequest, ChildCreatedDto, ChildDetailDto, CreateChildRequest, InviteDto, RecordVisitRequest, StartConsolidationRequest } from "@lynxi/api-client";
import { useMutation, useQuery, useQueryClient, type QueryClient } from "@tanstack/react-query";

/** The generated client types each call as a union over status codes; the shared http function throws on anything but success. */
function ok<R extends { status: number; data: unknown }>(response: R): Extract<R, { status: 200 | 201 }>["data"] {
  return response.data as Extract<R, { status: 200 | 201 }>["data"];
}

export const keys = {
  children: ["children"] as const,
  child: (id: string) => ["child", id] as const,
  clinicians: ["clinicians"] as const,
  alerts: ["alerts"] as const,
};

/** Called after a write and when the server says a child changed. */
export function refreshChild(queries: QueryClient, id: string): void {
  void queries.invalidateQueries({ queryKey: keys.children });
  void queries.invalidateQueries({ queryKey: keys.child(id) });
  void queries.invalidateQueries({ queryKey: keys.alerts });
}

export const useChildren = () => useQuery({ queryKey: keys.children, queryFn: async () => ok(await client.listChildren()) });
export const useChild = (id: string) => useQuery({ queryKey: keys.child(id), queryFn: async () => ok(await client.getChild(id)), retry: false });
export const useClinicians = () => useQuery({ queryKey: keys.clinicians, queryFn: async () => ok(await client.listClinicians()), staleTime: 5 * 60_000 });
export const useAlerts = () => useQuery({ queryKey: keys.alerts, queryFn: async () => ok(await client.listAlerts()) });

/** A write on one child's file. On success the fresh page replaces the cached one; on any failure the file is read again. */
function useChildAction<Input>(id: string, call: (input: Input) => Promise<ChildDetailDto>) {
  const queries = useQueryClient();
  return useMutation({
    mutationFn: call,
    onSuccess: async (page) => {
      await queries.cancelQueries({ queryKey: keys.child(id) }); // an older read still in flight must not land on top of this answer
      queries.setQueryData(keys.child(id), page);
      void queries.invalidateQueries({ queryKey: keys.children });
      void queries.invalidateQueries({ queryKey: keys.alerts });
    },
    onError: () => refreshChild(queries, id),
  });
}

export const useChangeRegime = (id: string) => useChildAction(id, async (request: ChangeRegimeRequest) => ok(await client.changeRegime(id, request)));
export const useRecordVisit = (id: string) => useChildAction(id, async (request: RecordVisitRequest) => ok(await client.recordVisit(id, request)));
export const useStartConsolidation = (id: string) => useChildAction(id, async (request: StartConsolidationRequest) => ok(await client.startConsolidation(id, request)));
export const useCompleteTreatment = (id: string) => useChildAction<void>(id, async () => ok(await client.completeTreatment(id)));
export const useAddNote = (id: string) => useChildAction(id, async (request: AddNoteRequest) => ok(await client.addNote(id, request)));

export function useNewInvite(id: string) {
  const queries = useQueryClient();
  return useMutation({ mutationFn: async () => ok(await client.newInvite(id)) as InviteDto, onSettled: () => refreshChild(queries, id) });
}

export function useCreateChild() {
  const queries = useQueryClient();
  return useMutation({
    mutationFn: async (request: CreateChildRequest) => ok(await client.createChild(request)) as ChildCreatedDto,
    onSuccess: () => void queries.invalidateQueries({ queryKey: keys.children }),
  });
}

export function useMarkAlertRead() {
  const queries = useQueryClient();
  return useMutation({ mutationFn: async (id: string) => void (await client.markAlertRead(id)), onSettled: () => void queries.invalidateQueries({ queryKey: keys.alerts }) });
}
