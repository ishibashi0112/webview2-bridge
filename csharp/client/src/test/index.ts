// 画面と C# の自動テスト。playwright.config.ts とテストだけが import する。配る画面には入らない
export { cavoTests, type CavoTestsOptions } from "./config.ts";
export { test, type App, type HeldResponse, type SavedFile } from "./app.ts";
export { expect } from "@playwright/test";
export { contractTests, type ContractTestsOptions } from "./contract.ts";
