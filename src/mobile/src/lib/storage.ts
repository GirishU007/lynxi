// src/mobile/src/lib/storage.ts
// Two places on the phone: ordinary storage for the timer and the day, and the phone's keychain for the sign-in.
// In a browser (development only) there is no keychain, so the sign-in falls back to ordinary storage.
import AsyncStorage from "@react-native-async-storage/async-storage";
import * as SecureStore from "expo-secure-store";
import { Platform } from "react-native";
import type { Storage } from "./store";

export const phoneStorage: Storage = {
  get: (key) => AsyncStorage.getItem(key),
  set: (key, value) => (value === null ? AsyncStorage.removeItem(key) : AsyncStorage.setItem(key, value)),
};

// Keychain keys allow letters, digits, ".", "-" and "_" only.
export const secretStorage: Storage =
  Platform.OS === "web"
    ? phoneStorage
    : {
        get: (key) => SecureStore.getItemAsync(key),
        set: (key, value) => (value === null ? SecureStore.deleteItemAsync(key) : SecureStore.setItemAsync(key, value)),
      };
