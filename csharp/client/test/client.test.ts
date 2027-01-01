import assert from "node:assert/strict";
import { createServer, type Server } from "node:http";
import type { AddressInfo } from "node:net";
import { afterEach, beforeEach, describe, test } from "node:test";
import { BridgeError, businessError, errorField, hasUnsaved, hasWebView2, httpTransport, isBusinessError, mockTransport, setUnsaved, webView2Transport } from "../src/index.ts";

interface Api {
  parts: { search(request: { keyword?: string }): Promise<{ items: string[] }>; clear(): Promise<void> };
}
interface Events {
  progress: { percent: number };
}

/** 失敗するはずの呼び出しから、そのエラーを取り出す */
async function failure(call: Promise<unknown>): Promise<unknown> {
  try {
    await call;
  } catch (e) {
    return e;
  }
  assert.fail("成功してしまった");
}

describe("webView2Transport", () => {
  /** window.chrome.webview の代わり。画面が送ったものを sent に貯め、receive で C# からの応答を流す */
  function fakeWebView2() {
    const sent: { id: string; method: string; params: unknown }[] = [];
    let listener: (event: { data: unknown }) => void = () => {};
    (globalThis as Record<string, unknown>)["chrome"] = {
      webview: {
        postMessage: (message: never) => sent.push(message),
        addEventListener: (_: string, l: typeof listener) => (listener = l),
      },
    };
    return { sent, receive: (data: unknown) => listener({ data }) };
  }
  afterEach(() => delete (globalThis as Record<string, unknown>)["chrome"]);

  test("応答を id で対応付ける（順番が入れ替わっても取り違えない）", async () => {
    const host = fakeWebView2();
    const transport = webView2Transport();
    const first = transport.call("parts.search", { keyword: "a" });
    const second = transport.call("parts.search", { keyword: "b" });
    assert.deepEqual(host.sent.map((m) => m.params), [{ keyword: "a" }, { keyword: "b" }]);
    host.receive({ jsonrpc: "2.0", id: host.sent[1]!.id, result: "B" });
    host.receive({ jsonrpc: "2.0", id: host.sent[0]!.id, result: null });
    assert.deepEqual(await Promise.all([first, second]), [null, "B"]);
  });

  test("C# のエラーは BridgeError になる", async () => {
    const host = fakeWebView2();
    const call = webView2Transport().call("parts.save");
    host.receive({ jsonrpc: "2.0", id: host.sent[0]!.id, error: { code: -32010, message: "在庫が足りません", data: { field: "qty" } } });
    const error = await failure(call);
    assert.ok(isBusinessError(error));
    assert.equal(error.message, "在庫が足りません");
    assert.equal(errorField(error), "qty");
  });

  test("通知は購読をやめるまで届き、1 つの購読者が失敗しても他に届く", (t) => {
    const log = t.mock.method(console, "error", () => {});
    const host = fakeWebView2();
    const transport = webView2Transport();
    const got: unknown[] = [];
    transport.on("progress", () => {
      throw new Error("わざと");
    });
    const off = transport.on("progress", (p) => got.push(p));
    host.receive({ jsonrpc: "2.0", method: "event.progress", params: { percent: 1 } });
    host.receive({ jsonrpc: "2.0", method: "event.other", params: {} });
    host.receive("関係ない文字列");
    host.receive(null);
    off();
    host.receive({ jsonrpc: "2.0", method: "event.progress", params: { percent: 2 } });
    assert.deepEqual(got, [{ percent: 1 }]);
    assert.equal(log.mock.callCount(), 2);
  });

  test("timeoutMs を過ぎたら失敗にし、遅れた応答は捨てる", async () => {
    const host = fakeWebView2();
    const call = webView2Transport({ timeoutMs: 10 }).call("parts.search");
    await assert.rejects(call, (e) => e instanceof BridgeError && !isBusinessError(e));
    host.receive({ jsonrpc: "2.0", id: host.sent[0]!.id, result: 1 });
  });

  test("ブラウザでは使えない", () => {
    assert.equal(hasWebView2(), false);
    assert.throws(() => webView2Transport());
  });
});

describe("setUnsaved", () => {
  // ブラウザの window の代わり。beforeunload が止められたかを返す
  const target = new EventTarget();
  const leave = () => !target.dispatchEvent(new Event("beforeunload", { cancelable: true }));
  const globals = globalThis as Record<string, unknown>;
  beforeEach(() => {
    globals["addEventListener"] = target.addEventListener.bind(target);
    globals["removeEventListener"] = target.removeEventListener.bind(target);
  });
  afterEach(() => {
    setUnsaved(false);
    for (const name of ["addEventListener", "removeEventListener", "chrome"]) delete globals[name];
  });

  test("true の間だけ画面を離れる前に確認し、exe の窓には変わったときだけ伝える", () => {
    const sent: unknown[] = [];
    globals["chrome"] = { webview: { postMessage: (message: unknown) => sent.push(message), addEventListener: () => {} } };
    assert.equal(leave(), false);
    setUnsaved(true);
    setUnsaved(true);
    assert.equal(hasUnsaved(), true);
    assert.equal(leave(), true);
    setUnsaved(false);
    assert.equal(leave(), false);
    assert.deepEqual(sent, ["cavo:unsaved", "cavo:saved"]);
  });

  test("ブラウザでも使える", () => {
    setUnsaved(true);
    assert.equal(leave(), true);
  });
});

describe("httpTransport", () => {
  let server: Server | undefined;
  afterEach(() => server?.close());

  async function serve(status: number, body: string): Promise<{ baseUrl: string; seen: string[] }> {
    const seen: string[] = [];
    server = createServer(async (request, response) => {
      let text = "";
      for await (const chunk of request) text += chunk;
      seen.push(`${request.method} ${request.url} ${text}`);
      response.writeHead(status).end(body);
    });
    await new Promise<void>((resolve) => server!.listen(0, "127.0.0.1", resolve));
    return { baseUrl: `http://127.0.0.1:${(server.address() as AddressInfo).port}/api/`, seen };
  }

  test("parts.search は POST /api/parts/search になる", async () => {
    const { baseUrl, seen } = await serve(200, '{"items":[]}');
    assert.deepEqual(await httpTransport({ baseUrl }).call("parts.search", { keyword: "a" }), { items: [] });
    assert.deepEqual(seen, ['POST /api/parts/search {"keyword":"a"}']);
  });

  test("戻り値の無いメソッドは null", async () => {
    const { baseUrl } = await serve(200, "null");
    assert.equal(await httpTransport({ baseUrl }).call("parts.clear"), null);
  });

  test("C# のエラーは WebView2 と同じ BridgeError になる", async () => {
    const { baseUrl } = await serve(422, '{"code":-32010,"message":"だめ","data":{"field":"qty"}}');
    const error = await failure(httpTransport({ baseUrl }).call("parts.save"));
    assert.equal(errorField(error), "qty");
  });

  test("途中の機器が返した HTML や接続できない場合も BridgeError になる", async () => {
    const { baseUrl } = await serve(502, "<html>");
    await assert.rejects(httpTransport({ baseUrl }).call("parts.search"), /HTTP 502/);
    await assert.rejects(httpTransport({ baseUrl: "http://127.0.0.1:1" }).call("parts.search"), /接続できません/);
  });
});

describe("mockTransport", () => {
  test("本物と同じく JSON を通し、通知も流せる", async () => {
    const stored = { items: ["a"] };
    const transport = mockTransport<Api, Events>(
      (emit) => ({
        parts: {
          search: ({ keyword }) => {
            emit("progress", { percent: 100 });
            if (keyword === "x") throw businessError("ありません", "keyword");
            return stored;
          },
          clear: () => {},
        },
      }),
      { delayMs: 0 },
    );
    const got: unknown[] = [];
    transport.on("progress", (p) => got.push(p));
    const result = await transport.call("parts.search", {});
    assert.deepEqual(result, stored);
    assert.notEqual(result, stored);
    assert.deepEqual(got, [{ percent: 100 }]);
    assert.equal(errorField(await failure(transport.call("parts.search", { keyword: "x" }))), "keyword");
    await assert.rejects(transport.call("parts.unknown"), /モックがありません/);
  });
});
