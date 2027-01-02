// 自動テストの前に 1 回だけ動く（cavoTests の globalSetup）。本物の C# をビルドし、画面の開発サーバーを 2 つ起動する。
import { execFile } from "node:child_process";
import { createRequire } from "node:module";
import { dirname, extname, join, resolve } from "node:path";
import { pathToFileURL } from "node:url";

/** @param {import("@playwright/test").FullConfig} config */
export default async function setup(config) {
  const web = dirname(config.configFile ?? join(process.cwd(), "playwright.config.ts"));
  const project = resolve(web, config.metadata["server"]);
  const servers = await Promise.allSettled([buildServer(project), startWeb(web, "development"), startWeb(web, "http")]);
  const close = async () => void (await Promise.all(servers.map((s) => s.status === "fulfilled" && "close" in s.value && s.value.close())));
  const [csharp, mock, http] = servers;
  if (csharp.status === "rejected" || mock.status === "rejected" || http.status === "rejected") {
    await close();
    throw servers.find((s) => s.status === "rejected")?.reason;
  }
  /** @type {import("../src/test/server.ts").TestSetup} */
  const ready = { web: { mock: mock.value.url, csharp: http.value.url }, server: { dll: csharp.value.dll, folder: extname(project) ? dirname(project) : project } };
  process.env["CAVO_TEST"] = JSON.stringify(ready); // テストを動かすプロセスに引き継がれる
  return close;
}

/**
 * @param {string} project
 * @returns {Promise<{ dll: string }>}
 */
function buildServer(project) {
  return new Promise((done, fail) => {
    execFile("dotnet", ["build", project, "-v", "quiet", "-nologo", "-getTargetResult:Build"], { maxBuffer: 2 ** 26 }, (error, stdout, stderr) => {
      if (error) fail(new Error(`C# のビルドに失敗しました: ${project}\n${stderr || stdout || error.message}`));
      else done({ dll: JSON.parse(stdout).TargetResults.Build.Items[0].FullPath });
    });
  });
}

/**
 * 画面の開発サーバー。pnpm dev と同時に動いてもよいよう、空いているポートを使い、作業用のフォルダも分ける
 * @param {string} root
 * @param {string} mode "http" なら C# につなぐ画面、ほかは仮のデータの画面になる（bridge.ts）
 */
async function startWeb(root, mode) {
  /** @type {any} */
  const vite = await import(pathToFileURL(createRequire(join(root, "package.json")).resolve("vite")).href);
  const server = await vite.createServer({
    root,
    mode,
    cacheDir: join(root, "node_modules", `.vite-test-${mode}`),
    logLevel: "error",
    clearScreen: false,
    server: { host: "127.0.0.1", port: 0, strictPort: false, hmr: false, watch: null, forwardConsole: false },
  });
  await server.listen();
  const { port } = server.httpServer.address();
  return { url: `http://127.0.0.1:${port}`, close: () => server.close() };
}
