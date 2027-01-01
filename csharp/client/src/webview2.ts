import { BridgeError, errorCodes, isBusinessError, Listeners, toBridgeError, type Transport } from "./transport.ts";

/** window.chrome.webview のうち使う部分 */
interface WebView2 {
  postMessage(message: unknown): void;
  addEventListener(type: "message", listener: (event: { data: unknown }) => void): void;
}

export interface WebView2Options {
  /** 応答を待つ上限。既定は 0 = 待ち続ける（ダイアログや重い処理を途中で失敗にしないため） */
  timeoutMs?: number;
  /** 画面の想定外のエラー（捕まえていない例外と Promise の失敗）を、exe のエラーの記録に残す。既定は true */
  reportErrors?: boolean;
}

/** 1 回の読み込みで記録に送る上限。同じエラーが繰り返し起きても、記録を埋め尽くさない */
const maxReportedErrors = 20;
let reporting = false;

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
  if (options.reportErrors ?? true) reportErrors(webview);
  const connection = connect(webview);
  return {
    call: (method, params) => connection.call(method, params, timeoutMs),
    on: (event, handler) => connection.listeners.add(event, handler),
  };
}

/** exe の C# を呼ぶ。土台の機能（saveFile など）が使う。exe の外では undefined */
export function callWebView2(method: string, params: unknown): Promise<unknown> | undefined {
  const webview = findWebView2();
  return webview ? connect(webview).call(method, params, 0) : undefined;
}

interface Connection {
  call(method: string, params: unknown, timeoutMs: number): Promise<unknown>;
  listeners: Listeners;
}

/** 応答の受け口は WebView2 につき 1 つ。通信路を作り直しても、土台の機能から呼んでも、同じ受け口で id を対応付ける */
const connections = new WeakMap<WebView2, Connection>();

function connect(webview: WebView2): Connection {
  const existing = connections.get(webview);
  if (existing) return existing;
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

  const connection: Connection = {
    call: (method, params, timeoutMs) =>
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
    listeners,
  };
  connections.set(webview, connection);
  return connection;
}

/**
 * 画面の想定外のエラーを C# に送り、%LOCALAPPDATA%\アプリ名\logs の記録に残す（WebViewBridge が書く）。
 * 利用者に見せる業務エラー（isBusinessError）は、想定したものなので送らない
 */
function reportErrors(webview: WebView2): void {
  if (reporting || typeof addEventListener !== "function") return; // 画面の作り直しで 2 回呼ばれても、1 回だけにする
  reporting = true;
  let sent = 0;
  const send = (message: string, stack: string | undefined) => {
    if (++sent > maxReportedErrors) return;
    webview.postMessage({ cavo: "error", message: message.slice(0, 2000), stack: (stack ?? "").slice(0, 8000), url: globalThis.location?.href ?? "" });
  };
  addEventListener("error", (event) => {
    const error = (event as ErrorEvent).error as { stack?: string } | undefined;
    send((event as ErrorEvent).message || String(error), error?.stack);
  });
  addEventListener("unhandledrejection", (event) => {
    const reason = (event as PromiseRejectionEvent).reason as { message?: string; stack?: string } | undefined;
    if (isBusinessError(reason)) return;
    send(reason?.message ?? String(reason), reason?.stack);
  });
}
