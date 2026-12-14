// src/mobile/src/lib/config.ts
// Addresses the app talks to, fixed when the app is built (EXPO_PUBLIC_ values are compiled in). The defaults are the local Docker stack.
export const API_URL = process.env.EXPO_PUBLIC_API_URL ?? "http://localhost:5080";
export const AUTH_URL = process.env.EXPO_PUBLIC_AUTH_URL ?? "http://localhost:8180/realms/lynxi";
export const AUTH_CLIENT = "lynxi-mobile";
