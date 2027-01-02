import { spawn } from "node:child_process";
import { createServer, type AddressInfo } from "node:net";

/** lib/test-setup.mjs が、テストの前に用意したもの */
export interface TestSetup {
  /** 画面の開発サーバーの URL */
  web: { mock: string; csharp: string };
  /** ビルドした *.WebHost と、そのプロジェクトのフォルダ */
  server: { dll: string; folder: string };
}

export function testSetup(): TestSetup {
  const json = process.env["CAVO_TEST"];
  if (!json) throw new Error("playwright.config.ts を cavoTests({ ... }) で書いてください");
  return JSON.parse(json) as TestSetup;
}

export interface CsharpServer {
  url: string;
  /** サーバーが出した記録 */
  log(): string;
  stop(): Promise<void>;
}

/** 本物の C# を 1 つ起動する。テストごとに起動するので、前のテストで保存した値は残らない（0.3 秒ほど） */
export async function startCsharp(): Promise<CsharpServer> {
  const { dll, folder } = testSetup().server;
  const url = `http://127.0.0.1:${await freePort()}`;
  const server = spawn("dotnet", [dll, "--urls", url], { cwd: folder, env: { ...process.env, ASPNETCORE_ENVIRONMENT: "Development" } });
  let log = "";
  server.stdout.on("data", (text) => (log += text));
  server.stderr.on("data", (text) => (log += text));
  const exited = new Promise<void>((resolve) => server.on("close", () => resolve()).on("error", (e) => ((log += e), resolve())));
  const kill = () => server.kill("SIGKILL");
  process.once("exit", kill);
  const stop = async () => {
    process.off("exit", kill);
    kill();
    await exited;
  };

  let running = true;
  void exited.then(() => (running = false));
  const deadline = Date.now() + 20_000;
  while (running && Date.now() < deadline) {
    if (await answers(url)) return { url, log: () => log, stop };
    await new Promise((resolve) => setTimeout(resolve, 20));
  }
  await stop();
  throw new Error(`C# の Web サーバーを起動できません: dotnet ${dll}\n${log}`);
}

async function answers(url: string): Promise<boolean> {
  try {
    await fetch(url);
    return true;
  } catch {
    return false;
  }
}

async function freePort(): Promise<number> {
  const server = createServer();
  await new Promise<void>((resolve) => server.listen(0, "127.0.0.1", resolve));
  const { port } = server.address() as AddressInfo;
  await new Promise((resolve) => server.close(resolve));
  return port;
}
