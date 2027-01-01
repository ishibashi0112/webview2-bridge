import { BridgeError, errorCodes, Listeners, toBridgeError, type Transport } from "./transport.ts";

/** window.chrome.webview のうち使う部分 */
interface WebView2 {
  postMessage(message: unknown): void;
  addEventListener(type: "message", listener: (event: { data: unknown }) => void): void;
}

export interface WebView2Options {
  /** 応答を待つ上限。既定は 0 = 待ち続ける（ダイアログや重い処理を途中で失敗にしないため） */
  timeoutMs?: number;
}

interface Pending {
  resolve(value: unknown): void;
  reject(error: unknown): void;
}

export function findWebView2(): WebView2 | undefined {
  return (globalThis as { chrome?: { webview?: WebView2 } }).chrome?.webview;
}

/** exe の中（WebView2）で動いているか */
export function hasWebView2(): boolean {
  return findWebView2() !== undefined;
}

/** exe の中で使う通信路。JSON-RPC 2.0 を postMessage に載せる */
export function webView2Transport(options: WebView2Options = {}): Transport {
  const webview = findWebView2();
  if (!webview) throw new Error("WebView2 の中ではありません");
  const timeoutMs = options.timeoutMs ?? 0;
  const pending = new Map<string, Pending>();
  const listeners = new Listeners();
  // 再読込の前に送った要求の応答を取り違えないよう、読み込みごとに違う接頭辞を付ける
  const prefix = Math.random().toString(36).slice(2, 8);
  let count = 0;

  webview.addEventListener("message", ({ data }) => {
    const message = data as { id?: unknown; result?: unknown; error?: unknown };
    const waiting = typeof message?.id === "string" ? pending.get(message.id) : undefined;
    if (!waiting) return listeners.dispatch(message);
    pending.delete(message.id as string);
    if (message.error === undefined) waiting.resolve(message.result);
    else waiting.reject(toBridgeError(message.error) ?? new BridgeError(errorCodes.connection, "応答の形が正しくありません"));
  });

  return {
    call: (method, params) =>
      new Promise((resolve, reject) => {
        const id = `${prefix}-${++count}`;
        webview.postMessage({ jsonrpc: "2.0", id, method, params });
        pending.set(id, { resolve, reject });
        if (timeoutMs > 0) {
          setTimeout(() => {
            if (pending.delete(id)) reject(new BridgeError(errorCodes.connection, `応答がありません: ${method}`));
          }, timeoutMs);
        }
      }),
    on: (event, handler) => listeners.add(event, handler),
  };
}
