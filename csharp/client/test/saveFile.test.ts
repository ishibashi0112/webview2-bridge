import assert from "node:assert/strict";
import { afterEach, describe, test } from "node:test";
import { isBusinessError, saveFile, webView2Transport } from "../src/index.ts";

const globals = globalThis as Record<string, unknown>;

/** window.chrome.webview の代わり。受け口は 1 つだけ持つ（2 つ目を足すと 1 つ目は呼ばれない） */
function fakeWebView2() {
  const sent: { id: string; method: string; params: Record<string, unknown> }[] = [];
  let listener: (event: { data: unknown }) => void = () => {};
  globals["chrome"] = {
    webview: {
      postMessage: (message: never) => sent.push(message),
      addEventListener: (_: string, l: typeof listener) => (listener = l),
    },
  };
  return {
    sent,
    /** 最後の要求に答える。送られるのは中身を読んだ後なので、1 回待ってから */
    async answer(reply: { result?: unknown; error?: unknown }) {
      await new Promise((resolve) => setTimeout(resolve, 0));
      listener({ data: { jsonrpc: "2.0", id: sent.at(-1)!.id, ...reply } });
    },
  };
}

afterEach(() => {
  delete globals["chrome"];
  delete globals["document"];
});

describe("saveFile（exe の中）", () => {
  test("C# に中身を Base64 で渡し、書いた場所を返す。文字列は UTF-8", async () => {
    const host = fakeWebView2();
    const saving = saveFile({ fileName: "在庫.csv", content: "\uFEFF品番\n", title: "CSV で保存", open: true });
    await host.answer({ result: { path: "C:\\data\\在庫.csv" } });
    assert.deepEqual(await saving, { status: "saved", path: "C:\\data\\在庫.csv" });
    const request = host.sent[0]!;
    assert.equal(request.method, "cavo.saveFile");
    assert.deepEqual({ ...request.params, content: undefined }, { title: "CSV で保存", fileName: "在庫.csv", content: undefined, open: true });
    assert.equal(Buffer.from(request.params["content"] as string, "base64").toString("utf8"), "\uFEFF品番\n");
  });

  test("場所が返らなければ［キャンセル］。Blob と Uint8Array もそのまま渡る", async () => {
    const host = fakeWebView2();
    const saving = saveFile({ fileName: "a.bin", content: new Blob([new Uint8Array([0, 255, 1])]) });
    await host.answer({ result: {} });
    assert.deepEqual(await saving, { status: "cancelled" });
    assert.deepEqual(host.sent[0]!.params, { title: "", fileName: "a.bin", content: "AP8B", open: false });

    const second = saveFile({ fileName: "b.bin", content: new Uint8Array([1, 2]) });
    await host.answer({ result: {} });
    await second;
    assert.equal(host.sent[1]!.params["content"], "AQI=");
  });

  test("書けなかったときの業務エラーはそのまま。有効にしていない exe では、直し方を書いたエラー", async () => {
    const host = fakeWebView2();
    const busy = saveFile({ fileName: "a.xlsx", content: "x" });
    await host.answer({ error: { code: -32010, message: "別のプロセスが使用中です" } });
    const error = await busy.catch((e: unknown) => e);
    assert.ok(isBusinessError(error));
    assert.equal(error.message, "別のプロセスが使用中です");

    const disabled = saveFile({ fileName: "a.xlsx", content: "x" });
    await host.answer({ error: { code: -32601, message: "メソッドがありません: cavo.saveFile" } });
    await assert.rejects(disabled, /WebViewBridgeOptions の FileSave/);
  });

  test("通信路と同じ受け口を使う（画面の呼び出しの応答を取りこぼさない）", async () => {
    const host = fakeWebView2();
    const transport = webView2Transport({ reportErrors: false });
    const saving = saveFile({ fileName: "a.txt", content: "x" });
    await host.answer({ result: {} });
    await saving;
    const call = transport.call("parts.search", {});
    await host.answer({ result: "ok" });
    assert.equal(await call, "ok");
  });
});

describe("saveFile（exe の外）", () => {
  test("ブラウザのダウンロードに渡す", async () => {
    const clicked: { href: string; download: string }[] = [];
    globals["document"] = {
      createElement: () => {
        const link = { href: "", download: "", click: () => clicked.push({ href: link.href, download: link.download }), remove: () => {} };
        return link;
      },
      body: { append: () => {} },
    };
    const result = await saveFile({ fileName: "在庫.csv", content: "x", type: "text/csv" });
    assert.deepEqual(result, { status: "downloaded", fileName: "在庫.csv" });
    assert.equal(clicked.length, 1);
    assert.equal(clicked[0]!.download, "在庫.csv");
    assert.match(clicked[0]!.href, /^blob:/);
  });
});
