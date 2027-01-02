import { readFile, writeFile } from "node:fs/promises";
import { expect, test as base, type Page } from "@playwright/test";
import { BridgeError, type Transport } from "../transport.ts";
import type { TestTarget } from "./config.ts";
import { startCsharp, testSetup, type CsharpServer } from "./server.ts";

/** 止めている応答 */
export interface HeldResponse {
  /** 画面がその処理を呼び、応答を待っている状態になるまで待つ */
  arrived(): Promise<void>;
  /** 応答を画面に届ける */
  release(): void;
  /** 応答が届かなかったことにする（通信が切れたときと同じ）。C# の処理は終わっている */
  lose(): void;
}

/**
 * テスト中のアプリ。createBridge(app) とすると、画面の操作とは別に C# を呼べる（ほかの人が先に保存した、など）。
 */
export interface App extends Pick<Transport, "call" | "on"> {
  /** 画面を開く。名前は web/src/screens/index.ts のもの */
  open(screen: string): Promise<void>;
  /** 次に呼ばれた 1 回の応答を、release か lose を呼ぶまで止める。method は "parts.save" の形 */
  hold(method: string): Promise<HeldResponse>;
  /** action（保存のボタンを押すなど）で、画面が saveFile に渡したファイルを受け取る */
  savedFile(action: () => Promise<unknown>): Promise<SavedFile>;
}

/** 画面が saveFile で保存したファイル */
export interface SavedFile {
  fileName: string;
  /** 中身。文字のファイルは new TextDecoder().decode(bytes) で読む（先頭の印は取れる） */
  bytes: Uint8Array;
}

interface Fixtures {
  /** テストの相手。playwright.config.ts の cavoTests が決める */
  target: TestTarget;
  /** 本物の C#。相手が仮のデータのときは undefined */
  csharp: CsharpServer | undefined;
  app: App;
}

/**
 * Playwright の test に、テスト中のアプリ app を足したもの。page など、Playwright のものもそのまま使える。
 * テストが見ていなくても、C# の想定外の例外か、画面の捕まえていないエラーがあれば失敗にする。
 */
export const test = base.extend<Fixtures>({
  target: ["mock", { option: true }],

  baseURL: async ({ target }, use) => use(testSetup().web[target]),

  csharp: async ({ target }, use, testInfo) => {
    if (target === "mock") return use(undefined);
    const server = await startCsharp();
    await use(server);
    await server.stop();
    if (testInfo.status === testInfo.expectedStatus) return;
    const path = testInfo.outputPath("csharp.log");
    await writeFile(path, server.log());
    testInfo.attachments.push({ name: "C# の記録", path, contentType: "text/plain" }); // attach は、読みにくい名前の写しを作る
  },

  app: async ({ page, csharp }, use) => {
    const calls = new Calls();
    const problems: Promise<string>[] = [];
    page.on("pageerror", (error) => problems.push(Promise.resolve(`画面: ${error.stack ?? error.message}`)));
    if (csharp) {
      page.on("response", (response) => {
        if (response.status() < 500 || !new URL(response.url()).pathname.startsWith("/api/")) return;
        problems.push(response.text().then((body) => `C#: ${new URL(response.url()).pathname} ${body}`, String));
      });
      await connect(page, csharp.url, calls);
    } else {
      await page.exposeFunction("__cavoTestHold", (method: string) => calls.hold(method)); // mock.ts が呼ぶ
    }

    await use({
      open: async (screen) => void (await page.goto(`/?screen=${encodeURIComponent(screen)}`)),
      hold: async (method) => calls.add(method),
      savedFile: async (action) => {
        const [download] = await Promise.all([page.waitForEvent("download"), action()]);
        return { fileName: download.suggestedFilename(), bytes: new Uint8Array(await readFile(await download.path())) };
      },
      call: (method, params) => callFromPage(page, method, params),
      on: () => {
        throw new Error("app では通知を受けられません。通知は、画面に出たもので確かめてください");
      },
    });

    calls.releaseAll();
    expect(await Promise.all(problems), "テスト中に、想定外のエラーが起きました").toEqual([]);
  },
});

/** 画面の /api/ の呼び出しを、このテストの C# へ回す */
async function connect(page: Page, url: string, calls: Calls): Promise<void> {
  await page.route(
    ({ pathname }) => pathname.startsWith("/api/"),
    async (route) => {
      const { pathname, search } = new URL(route.request().url());
      const to = { url: url + pathname + search };
      const method = pathname.slice("/api/".length).replace("/", ".");
      try {
        if (!calls.isHeld(method)) return await route.continue(to);
        const response = await route.fetch(to);
        if (await calls.hold(method)) return await route.abort();
        await route.fulfill({ response });
      } catch {
        await route.abort().catch(() => {}); // テストが終わって、画面か C# がもう無い
      }
    },
  );
}

/** 画面の bridge.ts で呼ぶ。相手が仮のデータでも C# でも、画面と同じ通信路と同じデータになる */
async function callFromPage(page: Page, method: string, params: unknown): Promise<unknown> {
  if (page.url() === "about:blank") throw new Error("先に app.open で画面を開いてください");
  const answer = await page.evaluate(
    async ({ method, params }) => {
      // @ts-expect-error 画面の開発サーバーにあるアプリのファイル。画面が使っているものと同じ bridge になる
      const { bridge } = await import("/src/bridge.ts");
      const [api, name] = method.split(".") as [string, string];
      try {
        return { result: await bridge[api][name](params) };
      } catch (error) {
        const { code, message, field } = error as BridgeError;
        return { error: { code, message, field } };
      }
    },
    { method, params },
  );
  if (answer.error) throw new BridgeError(answer.error.code, answer.error.message, answer.error.field);
  return answer.result;
}

/** 止める応答の順番待ち */
class Calls {
  private readonly held: { method: string; arrive(): void; lost: Promise<boolean>; finish(lost: boolean): void }[] = [];
  private readonly waiting: ((lost: boolean) => void)[] = [];
  private readonly seen: string[] = [];

  add(method: string): HeldResponse {
    let arrive!: () => void;
    let finish!: (lost: boolean) => void;
    const arrived = new Promise<void>((resolve) => (arrive = resolve));
    const lost = new Promise<boolean>((resolve) => (finish = resolve));
    this.held.push({ method, arrive, lost, finish });
    return {
      arrived: async () => {
        let timer: ReturnType<typeof setTimeout> | undefined;
        const late = new Promise<never>((_, reject) => {
          timer = setTimeout(() => reject(new Error(`${method} が呼ばれません（5 秒待ちました）。呼ばれたもの: ${this.seen.join("、") || "なし"}`)), 5000);
        });
        await Promise.race([arrived, late]).finally(() => clearTimeout(timer));
      },
      release: () => finish(false),
      lose: () => finish(true),
    };
  }

  isHeld(method: string): boolean {
    const held = this.held.some((h) => h.method === method);
    if (!held) this.seen.push(method);
    return held;
  }

  /** 止めることになっていれば、release か lose を待つ。戻り値は、応答が届かなかったことにするか */
  async hold(method: string): Promise<boolean> {
    if (!this.isHeld(method)) return false;
    const [held] = this.held.splice(this.held.findIndex((h) => h.method === method), 1);
    held!.arrive();
    this.waiting.push(held!.finish);
    return held!.lost;
  }

  releaseAll(): void {
    for (const finish of this.waiting) finish(false);
  }
}
