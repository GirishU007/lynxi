// src/web/src/components/Shell.tsx
// The frame around every signed-in page: navigation, language, who is signed in. Also starts live updates.
"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useState, type ReactNode } from "react";
import { useAlerts, useMarkAlertRead } from "@/lib/api";
import { useSession } from "@/lib/auth";
import { formatMoment } from "@/lib/format";
import { codeKey, useI18n, type Lang } from "@/lib/i18n";
import { useLiveUpdates } from "@/lib/live";

export function Shell({ children }: { children: ReactNode }) {
  const { t, lang, setLang } = useI18n();
  const { me, signOut } = useSession();
  const pathname = usePathname();
  const live = useLiveUpdates();
  return (
    <div className="web">
      <aside>
        <div className="brand">
          <b>{t("app.name")}</b>
          <em>{t("app.tagline")}</em>
        </div>
        <nav>
          <Link href="/" className={pathname === "/" || (pathname.startsWith("/children/") && pathname !== "/children/new") ? "on" : ""}>
            {t("nav.children")}
          </Link>
          {me.isPrescriber ? (
            <Link href="/children/new" className={pathname === "/children/new" ? "on" : ""}>
              {t("nav.addChild")}
            </Link>
          ) : null}
        </nav>
        <p className="demo">{t("app.demo")}</p>
        <label className="lang">
          {t("nav.language")}
          <select value={lang} onChange={(event) => setLang(event.target.value as Lang)}>
            <option value="fr">Français</option>
            <option value="en">English</option>
          </select>
        </label>
        <div className="me">
          <strong>{me.name}</strong>
          <span>{t(codeKey("role", me.clinicianRole, "common.none"))}</span>
          <span>{me.practiceName}</span>
          <button className="link" onClick={signOut}>
            {t("nav.signOut")}
          </button>
        </div>
      </aside>
      <main>
        {live ? null : (
          <p className="alert Medium" role="status">
            {t("live.paused")}
          </p>
        )}
        {children}
      </main>
    </div>
  );
}

/** The alert bell: what the hourly check raised for this clinician (a prescriber sees their own children's, the others see all). */
export function Bell() {
  const { t, lang } = useI18n();
  const router = useRouter();
  const alerts = useAlerts();
  const markRead = useMarkAlertRead();
  const [open, setOpen] = useState(false);
  const list = alerts.data ?? [];
  const unread = list.filter((a) => !a.readAt).length;
  const unreadText = t(unread === 1 ? "bell.unread.one" : "bell.unread", { n: unread });
  useEffect(() => {
    if (!open) return;
    const onKey = (event: KeyboardEvent) => event.key === "Escape" && setOpen(false);
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [open]);
  return (
    <div className="bell">
      <button className="bellbtn" aria-expanded={open} aria-label={`${t("bell.label")}, ${unreadText}`} onClick={() => setOpen(!open)}>
        <span aria-hidden="true">🔔</span>
        <strong>{t("bell.label")}</strong>
        <em data-testid="unread">{unreadText}</em>
      </button>
      {open ? (
        <ul className="belllist">
          {list.length === 0 ? <li className="muted">{t("bell.empty")}</li> : null}
          {list.map((alert) => (
            <li key={alert.id}>
              <button
                className={alert.readAt ? "read" : "unread"}
                onClick={() => {
                  if (!alert.readAt) markRead.mutate(alert.id);
                  router.push(`/children/${alert.childId}`);
                }}
              >
                <strong>{t("bell.item", { name: `${alert.childFirstName} ${alert.childLastName}`, flag: t(codeKey("bell.flag", alert.flag, "common.none")) })}</strong>
                <span>{formatMoment(alert.raisedAt, lang)}</span>
              </button>
            </li>
          ))}
        </ul>
      ) : null}
    </div>
  );
}
