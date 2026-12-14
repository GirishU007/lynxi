// src/web/src/components/Providers.tsx
"use client";

import { ApiError } from "@lynxi/api-client";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { usePathname } from "next/navigation";
import { useState, type ReactNode } from "react";
import { Shell } from "@/components/Shell";
import { CALLBACK_PATH, SignedIn } from "@/lib/auth";
import { LanguageProvider } from "@/lib/i18n";

/** One frame, and so one live connection, for the whole signed-in visit. The sign-in return page has no session yet. */
function Frame({ children }: { children: ReactNode }) {
  return usePathname() === CALLBACK_PATH ? <>{children}</> : <Shell>{children}</Shell>;
}

export function Providers({ children }: { children: ReactNode }) {
  const [queries] = useState(
    () =>
      new QueryClient({
        defaultOptions: {
          queries: {
            staleTime: 15_000,
            // A refusal from the API will not change on a second try; only a lost connection is worth retrying.
            retry: (failures, error) => !(error instanceof ApiError) && failures < 2,
          },
        },
      }),
  );
  return (
    <QueryClientProvider client={queries}>
      <LanguageProvider>
        <SignedIn>
          <Frame>{children}</Frame>
        </SignedIn>
      </LanguageProvider>
    </QueryClientProvider>
  );
}
