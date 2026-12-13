// src/shared/api-client/orval.config.cjs
// Generates typed fetch functions and types from the API's published contract (ADR 0007).
// The contract file is written by the API tests: dotnet test with LYNXI_UPDATE_OPENAPI=1.
module.exports = {
  lynxi: {
    input: "../openapi.json",
    output: {
      target: "./src/generated/lynxi.ts",
      client: "fetch",
      mode: "single",
      clean: true,
      override: { mutator: { path: "./src/http.ts", name: "http" } },
    },
  },
};
