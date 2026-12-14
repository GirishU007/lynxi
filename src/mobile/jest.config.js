// src/mobile/jest.config.js
module.exports = {
  preset: "jest-expo",
  testPathIgnorePatterns: ["/node_modules/", "/e2e/", "/dist/"],
  // The client lives outside this folder; its helpers are found here.
  moduleDirectories: ["node_modules", "<rootDir>/node_modules"],
  moduleNameMapper: { "^@lynxi/api-client$": "<rootDir>/../shared/api-client/src/index.ts" },
  // Tests run as if the phone were in the practice's time zone, so "midnight" means the same on every machine.
  globalSetup: "<rootDir>/jest.global.js",
};
