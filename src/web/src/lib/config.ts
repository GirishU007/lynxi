// src/web/src/lib/config.ts
// Addresses the browser talks to. Both are fixed when the site is built (NEXT_PUBLIC_ values are compiled in).
export const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5080";
export const AUTH_URL = process.env.NEXT_PUBLIC_AUTH_URL ?? "http://localhost:8180/realms/lynxi";
export const AUTH_CLIENT = "lynxi-web";
