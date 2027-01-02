# @ishibashi0112/cavo

[Cavo](https://github.com/ishibashi0112/webview2-bridge/tree/main/csharp#readme) は、C# と Web の技術で Windows のデスクトップアプリを作るためのフレームワークです。
窓は WinForms、画面は WebView2 の中の Vite + TypeScript、処理は C# で書きます。

このパッケージには、次の 5 つが入っています。

- **画面側の通信路**: `import { webView2Transport, httpTransport, mockTransport } from "@ishibashi0112/cavo"`。依存パッケージは 0 で、React などに縛られません
- **自動テストの部品**: `import { test, expect } from "@ishibashi0112/cavo/test"`。同じテストを、仮のデータと本物の C# の両方に流します。使うアプリだけが `@playwright/test` と `fast-check` を入れます
- **C# の土台**: `pnpm cavo sync` が、アプリの `src/` に `Cavo`、`Cavo.WinForms`、`Cavo.TypeGen` を書き出します
- **手引き**: 同じ `pnpm cavo sync` が、`docs/cavo/`、`.claude/skills/cavo-*/`、`AGENTS.md` の Cavo の決まりを書き出します。人と AI が同じものを読みます
- **見本のアプリ**: `sample/`。手引きから読む、書き方の手本です

`pnpm cavo sync --check` は、土台と手引きがこの版と同じかを確かめます。`pnpm cavo spec` は、画面の決まり（`spec.md`）の 1 行ずつに、同じ名前のテストがあるかを確かめます。

使い方とアプリの始め方は、[Cavo の README](https://github.com/ishibashi0112/webview2-bridge/tree/main/csharp#readme) にあります。

## ライセンス

MIT
