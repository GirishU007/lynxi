// src/mobile/src/lib/sound.ts
// The alarm with the app open: the beep loops and the phone vibrates until the parent stops the timer (SME Q15).
import { type AudioPlayer, createAudioPlayer, setAudioModeAsync } from "expo-audio";
import { Platform, Vibration } from "react-native";

let player: AudioPlayer | null = null;

export function startAlarmSound(): void {
  if (player) return;
  try {
    // The alarm must be heard even when the phone's ringer switch is on silent, as a kitchen timer would be.
    void setAudioModeAsync({ playsInSilentMode: true });
    player = createAudioPlayer(require("../../assets/alarm.wav"));
    player.loop = true;
    player.play();
    if (Platform.OS !== "web") Vibration.vibrate([0, 400, 300], true);
  } catch {
    // A phone that cannot play the sound still shows the flashing screen.
  }
}

export function stopAlarmSound(): void {
  if (Platform.OS !== "web") Vibration.cancel();
  if (!player) return;
  try {
    player.pause();
    player.remove();
  } catch {
    // Already gone.
  }
  player = null;
}
