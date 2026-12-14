// src/web/src/app/children/new/page.tsx
// The first visit: creates the child's file with the starting plan and examination, and the family's invitation code.
"use client";

import { AcuityTest, AmblyopiaCause, Eye, PatchType, PatchingRegime, type CreateChildRequest } from "@lynxi/api-client";
import Link from "next/link";
import { useState, type FormEvent } from "react";
import { InviteCode } from "@/components/Bits";
import { AcuityFields } from "@/components/Dialogs";
import { useClinicians, useCreateChild } from "@/lib/api";
import { useSession } from "@/lib/auth";
import { codeKey, useI18n } from "@/lib/i18n";
import { errorKey } from "@/lib/text";

export default function NewChildPage() {
  const { t } = useI18n();
  const { me } = useSession();
  const clinicians = useClinicians();
  const create = useCreateChild();
  const [form, setForm] = useState({
    firstName: "",
    lastName: "",
    dateOfBirth: "",
    amblyopicEye: "",
    cause: "",
    wearsGlasses: false,
    leadClinicianId: me.id ?? "",
    regime: "",
    patchType: "",
    prescriptionNote: "",
    acuity: "",
    test: AcuityTest.Symbols as string,
    fellow: "",
    lang: "",
    tno: "",
  });
  const [asked, setAsked] = useState(false);
  const set = <K extends keyof typeof form>(key: K, value: (typeof form)[K]) => setForm((f) => ({ ...f, [key]: value }));
  const incomplete = !form.firstName.trim() || !form.lastName.trim() || !form.dateOfBirth || form.acuity === "" || !form.amblyopicEye || !form.cause || !form.regime || !form.patchType;

  const submit = (event: FormEvent) => {
    event.preventDefault();
    setAsked(true);
    if (incomplete || create.isPending) return;
    const request = {
      firstName: form.firstName.trim(),
      lastName: form.lastName.trim(),
      dateOfBirth: form.dateOfBirth,
      amblyopicEye: form.amblyopicEye,
      cause: form.cause,
      wearsGlasses: form.wearsGlasses,
      leadClinicianId: form.leadClinicianId || null,
      regime: form.regime,
      patchType: form.patchType,
      prescriptionNote: form.prescriptionNote.trim() || null,
      acuityTenths: form.acuity === "none" ? null : Number(form.acuity),
      notMeasurable: form.acuity === "none",
      test: form.test,
      fellowEyeTenths: form.fellow ? Number(form.fellow) : null,
      langScore: form.lang === "" ? null : Number(form.lang),
      tnoResult: form.tno.trim() || null,
    } as CreateChildRequest;
    create.mutate(request);
  };

  // Every clinical choice starts empty: nothing reaches the family that the clinician did not pick.
  const options = (prefix: string, values: Record<string, string>) => [
    <option key="" value="">
      {t("common.choose")}
    </option>,
    ...Object.values(values).map((value) => (
      <option key={value} value={value}>
        {t(codeKey(prefix, value, "common.none"))}
      </option>
    )),
  ];

  if (create.data) {
    const created = create.data.child.summary;
    return (
      <>
        <div className="panel done">
          <h1>{t("new.done.title", { name: `${created.firstName} ${created.lastName}` })}</h1>
          <InviteCode invite={create.data.invite} />
          <Link className="btn primary" href={`/children/${created.id}`}>
            {t("new.done.open")}
          </Link>
        </div>
      </>
    );
  }

  return (
    <>
      <Link href="/" className="link">
        {t("child.back")}
      </Link>
      <div className="w-top">
        <div>
          <h1>{t("new.title")}</h1>
          <p className="muted">{t("new.help")}</p>
        </div>
      </div>
      {!me.isPrescriber ? <p className="alert Medium">{t("readOnly")}</p> : null}
      <form className="form" onSubmit={submit}>
        <fieldset className="panel" disabled={!me.isPrescriber}>
          <legend>{t("new.section.child")}</legend>
          <label>
            {t("new.firstName")}
            <input type="text" maxLength={80} value={form.firstName} onChange={(event) => set("firstName", event.target.value)} />
          </label>
          <label>
            {t("new.lastName")}
            <input type="text" maxLength={80} value={form.lastName} onChange={(event) => set("lastName", event.target.value)} />
          </label>
          <label>
            {t("new.dateOfBirth")}
            <input type="date" max={me.today ?? undefined} value={form.dateOfBirth} onChange={(event) => set("dateOfBirth", event.target.value)} />
          </label>
          <label>
            {t("new.eye")}
            <select value={form.amblyopicEye} onChange={(event) => set("amblyopicEye", event.target.value)}>
              {options("eye", Eye)}
            </select>
          </label>
          <label>
            {t("new.cause")}
            <select value={form.cause} onChange={(event) => set("cause", event.target.value)}>
              {options("cause", AmblyopiaCause)}
            </select>
          </label>
          <label className="radio">
            <input type="checkbox" checked={form.wearsGlasses} onChange={(event) => set("wearsGlasses", event.target.checked)} />
            {t("new.glasses")}
          </label>
          <label>
            {t("new.clinician")}
            <select value={form.leadClinicianId} onChange={(event) => set("leadClinicianId", event.target.value)}>
              {(clinicians.data ?? [])
                .filter((c) => c.role !== "PracticeAdmin")
                .map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.name}
                  </option>
                ))}
            </select>
          </label>
        </fieldset>
        <fieldset className="panel" disabled={!me.isPrescriber}>
          <legend>{t("new.section.plan")}</legend>
          <label>
            {t("new.regime")}
            <select value={form.regime} onChange={(event) => set("regime", event.target.value)}>
              {options("regime", PatchingRegime)}
            </select>
          </label>
          <label>
            {t("new.patch")}
            <select value={form.patchType} onChange={(event) => set("patchType", event.target.value)}>
              {options("patch", PatchType)}
            </select>
          </label>
          <label>
            {t("new.optional", { label: t("new.comment") })}
            <textarea rows={2} maxLength={500} value={form.prescriptionNote} onChange={(event) => set("prescriptionNote", event.target.value)} />
          </label>
        </fieldset>
        <fieldset className="panel" disabled={!me.isPrescriber}>
          <legend>{t("new.section.exam")}</legend>
          <AcuityFields acuity={form.acuity} onAcuity={(value) => set("acuity", value)} test={form.test} onTest={(value) => set("test", value)} label={t("new.acuity")} />
          <label>
            {t("new.optional", { label: t("new.fellow") })}
            <select value={form.fellow} onChange={(event) => set("fellow", event.target.value)}>
              <option value="">{t("common.none")}</option>
              {Array.from({ length: 10 }, (_, i) => i + 1).map((n) => (
                <option key={n} value={n}>
                  {t("acuity.tenths", { n })}
                </option>
              ))}
            </select>
          </label>
          <label>
            {t("new.optional", { label: t("new.lang") })}
            <select value={form.lang} onChange={(event) => set("lang", event.target.value)}>
              <option value="">{t("child.first.notDone")}</option>
              {[0, 1, 2, 3].map((n) => (
                <option key={n} value={n}>
                  {t("child.first.langValue", { n })}
                </option>
              ))}
            </select>
          </label>
          <label>
            {t("new.optional", { label: t("new.tno") })}
            <input type="text" maxLength={40} value={form.tno} onChange={(event) => set("tno", event.target.value)} />
          </label>
        </fieldset>
        <div className="formend">
          <p className="err" role="alert">
            {create.error ? t(errorKey(create.error)) : asked && incomplete ? t("new.required") : ""}
          </p>
          <button className="btn primary" disabled={!me.isPrescriber || create.isPending}>
            {t("new.save")}
          </button>
        </div>
      </form>
    </>
  );
}
