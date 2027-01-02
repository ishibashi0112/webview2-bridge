import { fileURLToPath } from "node:url";
import { devices, type PlaywrightTestConfig } from "@playwright/test";

/** テストの相手。mock = 仮のデータ（mock.ts）、csharp = 本物の C#（*.WebHost） */
export type TestTarget = "mock" | "csharp";

export interface CavoTestsOptions {
  /** 本物の C# を動かす Web サーバーのプロジェクト。playwright.config.ts からの相対パス（"../Warehouse.WebHost"） */
  server: string;
}

/**
 * playwright.config.ts の中身。web/src にある *.test.ts を、仮のデータと本物の C# の両方に流す。
 * 画面の開発サーバーと C# のビルドは自動で行う。pnpm dev や pnpm server を動かしている間でもよい。
 *   export default cavoTests({ server: "../Warehouse.WebHost" });
 */
export function cavoTests({ server }: CavoTestsOptions): PlaywrightTestConfig<{ target: TestTarget }> {
  const executablePath = process.env["CAVO_TEST_BROWSER"];
  return {
    testDir: "src",
    testMatch: "**/*.test.ts",
    globalSetup: fileURLToPath(new URL("../../lib/test-setup.mjs", import.meta.url)),
    metadata: { server },
    fullyParallel: true,
    forbidOnly: process.env["CI"] !== undefined,
    reporter: "list",
    use: {
      ...devices["Desktop Chrome"],
      locale: "ja-JP",
      actionTimeout: 5000, // 無い要素を待ち続けず、早く落とす
      screenshot: "only-on-failure",
      // Windows では、入っている Edge を使う。WebView2 と同じ中身で、ブラウザをダウンロードしなくてよい
      ...(executablePath ? { launchOptions: { executablePath } } : process.platform === "win32" ? { channel: "msedge" } : {}),
    },
    projects: [
      { name: "mock", use: { target: "mock" }, grepInvert: /@csharp/ },
      { name: "csharp", use: { target: "csharp" } },
    ],
  };
}
