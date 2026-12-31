import { BridgeError, errorCodes, Listeners, toBridgeError, type Transport } from "./transport.ts";

export interface HttpOptions {
  /** 例: "/api"。parts.search は POST /api/parts/search、通知は GET /api/events になる */
  baseUrl: string;
}

/**
 * Web サーバーに置いた同じ C# を呼ぶ通信路。Web アプリに移るときは、WebView2 用の代わりにこれを渡すだけでよい。
 * 通知は Server-Sent Events（ブラウザ標準の EventSource。切れたら自動でつなぎ直す）で受ける。
 */
export function httpTransport({ baseUrl }: HttpOptions): Transport {
  const base = baseUrl.replace(/\/+$/, "");
  const listeners = new Listeners();
  let events: EventSource | undefined;

  return {
    async call(method, params) {
      let status = 0;
      let text = "";
      try {
        const response = await fetch(`${base}/${method.replace(".", "/")}`, {
          method: "POST",
          headers: { "content-type": "application/json" },
          body: JSON.stringify(params ?? {}),
        });
        status = response.status;
        text = await response.text();
      } catch {
        throw new BridgeError(errorCodes.connection, "サーバーに接続できません");
      }
      const body = parse(text);
      if (status >= 200 && status < 300 && body !== undefined) return body;
      throw toBridgeError(body) ?? new BridgeError(errorCodes.connection, `サーバーの応答が正しくありません（HTTP ${status}）`);
    },
    on(event, handler) {
      if (!events) {
        events = new EventSource(`${base}/events`);
        events.onmessage = ({ data }) => listeners.dispatch(parse(data as string));
      }
      return listeners.add(event, handler);
    },
  };
}

function parse(text: string): unknown {
  try {
    return JSON.parse(text);
  } catch {
    return undefined;
  }
}
