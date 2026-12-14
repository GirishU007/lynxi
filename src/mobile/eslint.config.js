// src/mobile/eslint.config.js
const expo = require("eslint-config-expo/flat");

module.exports = [
  { ignores: ["dist/**", ".expo/**", "node_modules/**", "playwright-report/**", "test-results/**"] },
  ...expo,
  {
    files: ["App.tsx", "src/**/*.tsx"],
    ignores: ["src/**/*.test.tsx"],
    rules: {
      // Every sentence comes from fr.ts and en.ts, so both languages stay complete. The two language names are shown in their own
      // language; the emoji are pictures, not words.
      "react/jsx-no-literals": ["error", { noStrings: true, ignoreProps: true, allowedStrings: ["Français", "English", "🏆", "👓", "🦸", "🎉", "🌟", "🎁", " : "] }],
    },
  },
];
