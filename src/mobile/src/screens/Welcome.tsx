// src/mobile/src/screens/Welcome.tsx
// Before the tabs: sign in, then (once) link the sign-in to a child with the clinic's invitation code.
import { redeemInvite } from "@lynxi/api-client";
import { useState } from "react";
import { StyleSheet, TextInput, View } from "react-native";
import { Mascot } from "../components/Drawings";
import { colour } from "../components/theme";
import { Body, Button, Card, Chip, Heading, Row } from "../components/ui";
import { failureKey } from "../lib/app";
import type { Key } from "../lib/fr";
import { useI18n } from "../lib/i18n";

export function Languages() {
  const { lang, setLang } = useI18n();
  return (
    <Row>
      <Chip label="Français" on={lang === "fr"} onPress={() => setLang("fr")} />
      <Chip label="English" on={lang === "en"} onPress={() => setLang("en")} />
    </Row>
  );
}

export function SignIn({ onSignIn, failed }: { onSignIn: () => void; failed: boolean }) {
  const { t } = useI18n();
  return (
    <View style={s.middle}>
      <Mascot size={96} />
      <Heading level={2}>{t("app.name")}</Heading>
      <Body centre>{t("signin.title")}</Body>
      <Body muted centre>
        {t("signin.lead")}
      </Body>
      {failed ? (
        <Body small style={s.error}>
          {t("signin.failed")}
        </Body>
      ) : null}
      <Button big label={t("signin.button")} onPress={onSignIn} testID="sign-in" />
      <Languages />
      <Body muted small centre>
        {t("signin.demo")}
      </Body>
    </View>
  );
}

/** A family joins only through a clinician's invitation (build plan, question 11). */
export function Invite({ onLinked, onSignOut }: { onLinked: () => void; onSignOut: () => void }) {
  const { t } = useI18n();
  const [code, setCode] = useState("");
  const [name, setName] = useState("");
  const [relation, setRelation] = useState("");
  const [error, setError] = useState<Key | null>(null);
  const [busy, setBusy] = useState(false);

  const send = () => {
    if (!code.trim() || !name.trim() || !relation.trim()) return setError("invite.missing");
    setBusy(true);
    setError(null);
    redeemInvite({ code: code.trim(), name: name.trim(), relation: relation.trim() })
      .then(onLinked)
      .catch((e: unknown) => setError(failureKey(e)))
      .finally(() => setBusy(false));
  };

  return (
    <View style={s.middle}>
      <Mascot size={72} />
      <Card style={s.form}>
        <Heading level={2}>{t("invite.title")}</Heading>
        <Body muted>{t("invite.lead")}</Body>
        <Body small>{t("invite.code")}</Body>
        <TextInput accessibilityLabel={t("invite.code")} style={s.input} value={code} onChangeText={setCode} autoCapitalize="characters" autoCorrect={false} />
        <Body small>{t("invite.name")}</Body>
        <TextInput accessibilityLabel={t("invite.name")} style={s.input} value={name} onChangeText={setName} maxLength={80} />
        <Body small>{t("invite.relation")}</Body>
        <TextInput accessibilityLabel={t("invite.relation")} style={s.input} value={relation} onChangeText={setRelation} maxLength={40} placeholder={t("invite.relationHint")} />
        {error ? (
          <Body small style={s.error}>
            {t(error)}
          </Body>
        ) : null}
        <Button big label={t("invite.button")} onPress={send} disabled={busy} />
        <Button kind="ghost" label={t("care.signOut")} onPress={onSignOut} />
      </Card>
    </View>
  );
}

export function Waiting({ failed, onRetry, onSignOut }: { failed: boolean; onRetry: () => void; onSignOut: () => void }) {
  const { t } = useI18n();
  return (
    <View style={s.middle}>
      <Mascot size={72} />
      <Body muted>{t(failed ? "error.start" : "common.loading")}</Body>
      {failed ? (
        <>
          <Button label={t("common.retry")} onPress={onRetry} />
          <Button kind="ghost" label={t("care.signOut")} onPress={onSignOut} />
        </>
      ) : null}
    </View>
  );
}

const s = StyleSheet.create({
  middle: { flex: 1, alignItems: "center", justifyContent: "center", padding: 24, gap: 14, backgroundColor: colour.bg },
  form: { alignSelf: "stretch" },
  input: { borderWidth: 1, borderColor: colour.line, borderRadius: 10, padding: 12, fontSize: 15, color: colour.ink, backgroundColor: colour.white },
  error: { color: "#b3261e" },
});
