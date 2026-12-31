import { hasWebView2, httpTransport, mockTransport, webView2Transport, type Transport } from "proto-bridge-client";
import { createBridge, type BridgeApi, type BridgeEvents } from "./bridge.generated.ts";
import { createMock } from "./mock.ts";

/**
 * 画面のコードは、この bridge だけを通して C# を呼ぶ（bridge.parts.search(...)）。
 * どこにつなぐかはここで決まるので、exe から Web アプリに移っても画面のコードは変わらない。
 * このファイルは React を使っていない。別の UI ライブラリに替えてもそのまま使える。
 */
export const bridge = createBridge(selectTransport());

function selectTransport(): Transport {
  if (hasWebView2()) return webView2Transport(); // exe の中
  if (import.meta.env.MODE === "http") return httpTransport({ baseUrl: "/api" }); // Web サーバー
  if (import.meta.env.DEV) return mockTransport<BridgeApi, BridgeEvents>(createMock); // 画面だけの開発
  throw new Error("この画面は専用のアプリから開いてください"); // 本番のビルドで、うっかりモックのデータを見せない
}
