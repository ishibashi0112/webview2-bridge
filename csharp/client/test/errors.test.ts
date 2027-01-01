import assert from "node:assert/strict";
import { test } from "node:test";
import { businessError, webView2Transport } from "../src/index.ts";

// 画面の想定外のエラーを exe の記録に送る。ファイルごとに別のプロセスで動くので、ここで一度だけ仕掛けを入れる

test("捕まえていない例外と Promise の失敗を C# に送る。業務エラーは送らず、20 件で止める", () => {
  const target = new EventTarget();
  const sent: unknown[] = [];
  const globals = globalThis as Record<string, unknown>;
  globals["addEventListener"] = target.addEventListener.bind(target);
  globals["chrome"] = { webview: { postMessage: (message: unknown) => sent.push(message), addEventListener: () => {} } };

  const fire = (type: string, fields: Record<string, unknown>) => target.dispatchEvent(Object.assign(new Event(type), fields));

  webView2Transport({ reportErrors: false });
  fire("error", { message: "送らない", error: new Error("送らない") });
  assert.deepEqual(sent, []);

  webView2Transport();
  webView2Transport(); // 2 回作っても、仕掛けは 1 つ
  fire("error", { message: "Uncaught TypeError: x is undefined", error: new TypeError("x is undefined") });
  fire("unhandledrejection", { reason: new Error("読み込みに失敗") });
  fire("unhandledrejection", { reason: businessError("在庫が足りません") });

  assert.equal(sent.length, 2);
  const [first, second] = sent as { cavo: string; message: string; stack: string }[];
  assert.equal(first?.cavo, "error");
  assert.equal(first?.message, "Uncaught TypeError: x is undefined");
  assert.match(first?.stack ?? "", /TypeError: x is undefined/);
  assert.equal(second?.message, "読み込みに失敗");

  for (let i = 0; i < 30; i++) fire("error", { message: `繰り返し ${i}`, error: new Error() });
  assert.equal(sent.length, 20);
});
