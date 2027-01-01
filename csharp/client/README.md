# @ishibashi0112/cavo

[Cavo](https://github.com/ishibashi0112/webview2-bridge/tree/main/csharp#readme) は、C# と Web の技術で Windows のデスクトップアプリを作るためのフレームワークです。
窓は WinForms、画面は WebView2 の中の Vite + TypeScript、処理は C# で書きます。

このパッケージには、次の 2 つが入っています。

- **画面側の通信路**: `import { webView2Transport, httpTransport, mockTransport } from "@ishibashi0112/cavo"`。依存パッケージは 0 で、React などに縛られません
- **C# の土台**: `pnpm cavo sync` が、アプリの `src/` に `Cavo`、`Cavo.WinForms`、`Cavo.TypeGen` を書き出します。`pnpm cavo sync --check` は、`src/` がこの版と同じかを確かめます

使い方とアプリの始め方は、[Cavo の README](https://github.com/ishibashi0112/webview2-bridge/tree/main/csharp#readme) にあります。

## ライセンス

MIT
