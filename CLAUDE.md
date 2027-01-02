# webview2-bridge
先に HANDOFF.md を読む。設計判断は HANDOFF.md §2 の狙いに従う。決めたことは HANDOFF.md §10 に追記する。

## ルール
- .NET Framework 4.8 / VB.NET / Newtonsoft.Json / SDK スタイル .vbproj。C# は `csharp/` だけに書く
- `csharp/` は C# だけで書くデスクトップアプリフレームワーク Cavo（2026-12-31〜）。VB 版とは独立で、下のルールとコマンドは VB 版のもの。先に `csharp/AGENTS.md` と `csharp/README.md` を読む。**Cavo 本体（`src/`・`client/`・見本・手引き）を変えるときは `.claude/skills/change-cavo/SKILL.md` の手順で、手引き（`csharp/AGENTS.md`、`csharp/docs/cavo/`、`csharp/.claude/skills/`）も同じ PR で直す**。`csharp/docs/app.md` と `csharp/docs/cavo/reference.md` はソースから作るので手で直さない。契約の正は C# の interface、配布物の外部パッケージは WebView2 SDK と System.Text.Json だけ（世界標準の部品は使ってよいが、足す前に利用者に確認する）、`csharp/client` は UI ライブラリに依存させない（`client/src/test` だけは、開発用の Playwright と fast-check を使う）。確認は `csharp/` で `pnpm check`（Claude Code on the web では `CAVO_TEST_BROWSER=/opt/pw-browsers/chromium` を付ける）
- dotnet/ 配下は netstandard2.0（Runtime, Contract）と net48（WinForms, Impl, Host）。Runtime と Contract は WebView2 に依存させない
  - 例外: `WebView2Bridge.Contract.Tests` は Mac で `dotnet test` するため net8.0（テスト専用）
- 公開するのは gen / client / create / test（npm）。VB ランタイム（Runtime / WinForms）は gen が `vb-runtime/` に同梱して各アプリへ書き出す（NuGet は保留）。Contract / Impl / Host / contract / apps はアプリ固有で公開しない
- `packages/gen/vb-runtime/` は `dotnet/WebView2Bridge.Runtime` と `WebView2Bridge.WinForms` のコピー、`packages/gen/template/myapp/` は `templates/myapp/` のコピー。手で編集せず `pnpm --filter @ishibashi0112/webview2-bridge-gen sync`（`pnpm build` で自動）で同期する。VB ランタイムや雛形を直したら gen のバージョンを上げる
- 新規アプリの骨組みは `pnpm create webview2-bridge <dir> --name <Name>`（= `webview2-bridge-gen init`。リポジトリ内では `pnpm gen init`）。雛形の唯一の正は `templates/myapp/`（プレースホルダは `MyApp` / `myapp`）
- ランタイム（Dispatcher 等）は別アセンブリなので、生成コードから Partial Class で拡張しない。生成 Dispatcher は `DispatcherExtensions` の拡張メソッド
- VB は Option Strict On。生成ファイルは手で編集しない（`Generated/` と `apps/web/src/generated/` は `pnpm gen` で全上書き）
- AddHostObjectToScript は使わない。通信は JSON-RPC over postMessage（HANDOFF.md §5）
- Microsoft.VisualBasic.Compatibility 名前空間は使わない
- フロントは Vite + React + TS、pnpm。localStorage 等は使わない
- 既存の旧スタイル .vbproj には触らない（このリポジトリには含めない）
- 契約は HTTP にも写せる形を保つ（HANDOFF.md §10「HTTP / OpenAPI」）: `pnpm gen` が `contract/openapi.json` を生成し、client の `HttpTransport` がその形で話す。画面のコードに fetch を直接書かない。イベントは補助通知に留め、業務の正しさをイベントに依存させない
- 自動テストは TypeScript だけ（VB にテストは書かない。`csharp/` は xunit を使う）。3 層 = `e2e/screen`（ブラウザ + MemoryTransport）/ `e2e/api`（実 exe の VB を `bridge.call` で直接）/ `e2e/host`（実 exe を画面操作）。部品は `packages/test`、設計は slnmix の `docs/HANDOFF-testing-2026-09.md`。React の操作・確認する要素には `data-testid="<画面>-<役割>"` を付ける。`bridge.ts` は開発ビルドでクライアントを `window.__webview2Bridge` に公開する（api 層が使う）。apps/web を変えたら `e2e/screen` のテストも直し、`pnpm --filter web test` を通す（Claude Code の完了条件）。api / host は Windows 実機のみ
- 日付は ISO 8601 文字列で往復する。VB 側で JSON を読むときは `JObject.Parse` ではなく `JsonRpc.ParseToken` を使う（Date 自動変換を防ぐ）
- 利用者に見せるエラーは業務エラー -32010（`JsonRpcException.Business(message, field)` / client の `isUserFacingError` / `errorField`。HANDOFF.md §5）。-32010〜-32019 が利用者向けの範囲
- 版上げのとき `pnpm gen:template` は `pnpm --filter @ishibashi0112/webview2-bridge-gen sync:vb-runtime` の後に走らせる（`pnpm build` は順序込みで面倒を見る）

## 名前
- npm: `@ishibashi0112/webview2-bridge-gen`（packages/gen）、`@ishibashi0112/webview2-bridge-client`（packages/client）、`create-webview2-bridge`（packages/create。スコープ無し）、`@ishibashi0112/webview2-bridge-test`（packages/test）
- 契約: `@webview2-bridge/contract`（contract/、private・非公開）
- NuGet: `WebView2Bridge.Runtime`（dotnet/WebView2Bridge.Runtime、名前空間 `WebView2Bridge.Runtime`）、`WebView2Bridge.WinForms`（dotnet/WebView2Bridge.WinForms）
- .NET（アプリ固有）: `WebView2Bridge.Contract` / `WebView2Bridge.Impl` / `WebView2Bridge.Host`
- 環境変数: `WEBVIEW2_BRIDGE_DEV_URL`（Debug 時に Vite dev server へ接続）、`WEBVIEW2_BRIDGE_DEV`（`1` で Release でも開発モード = F12 / F5 等が効く。Debug は常に開発モード）

## コマンド
- `pnpm install` / `pnpm gen` / `pnpm gen:check` / `pnpm -r test` / `pnpm -r typecheck`
- `pnpm --filter web test`（screen。Mac は初回 `npx playwright install chromium`。Claude Code on the web の環境は Chromium をダウンロードできないので `E2E_BROWSER_EXECUTABLE=/opt/pw-browsers/chromium` を付ける。同梱 Chromium へのシンボリックリンクで、同梱版が変わっても追従する）/ `pnpm --filter web test:e2e`（api + host。Windows のみ）/ `pnpm --filter web test:doctor`
- `pnpm --filter web dev`（http://localhost:5173、MemoryTransport で動く） / `pnpm --filter web build`（→ apps/web/dist）
- `dotnet build dotnet/WebView2Bridge.Contract` （Mac と Claude Code on the web でも通ること）
- `dotnet test dotnet/WebView2Bridge.Contract.Tests` （Mac と Claude Code on the web で通ること）
- `dotnet build dotnet/WebView2Bridge.sln` （Windows。Mac と Claude Code on the web でもビルドだけは通る）
- `pnpm build`（packages/* を dist/ に。公開用）/ `pnpm pack:npm` / `dotnet pack dotnet/WebView2Bridge.Runtime -c Release -o artifacts/nuget`
- 公開は RELEASING.md の手順（Mac から。バージョンは packages/*/package.json と dotnet/Directory.Build.props の WebView2BridgeVersion）
- Mac の dotnet SDK は `~/.dotnet` に導入済み（`export PATH="$HOME/.dotnet:$PATH"`）
- Claude Code on the web は環境 `webview2-bridge (.NET)` を使う（setup script が .NET SDK 8 を入れる。Custom ネットワークで `builds.dotnet.microsoft.com` / `packages.microsoft.com` / `api.nuget.org` が通る）。`dotnet` は `/usr/share/dotnet` の Microsoft ビルド（`dotnet-sdk-8.0`）で PATH 済み。WinForms（Host.exe）までビルドでき `dotnet test` も通るが、実行（WebView2）と `test:e2e` は Windows のみ。雛形の確認は `pnpm gen init <dir> --name X` → `dotnet build dotnet/X.sln -c Release`。雛形側の `pnpm install` → `E2E_BROWSER_EXECUTABLE=/opt/pw-browsers/chromium pnpm test` も通る（雛形は npm の最新版 Playwright を入れるので、同梱 Chromium と版がずれる。この指定が必須）

## Windows での実行確認（Phase 3）
1. `pnpm --filter web dev` を起動
2. `set WEBVIEW2_BRIDGE_DEV_URL=http://localhost:5173` して `dotnet run --project dotnet/WebView2Bridge.Host`（Debug）
3. 環境変数なしの確認は `pnpm --filter web build` → `dotnet build dotnet/WebView2Bridge.sln` → exe を起動（`https://app.local/index.html`）
4. 自動テスト: `pnpm --filter web test:doctor`（ブラウザ / exe の CDP 起動 / DB）→ `pnpm --filter web test:e2e`（api 4 件 + host 2 件。dev サーバーは自動起動）
