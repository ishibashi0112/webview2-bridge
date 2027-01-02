<h1>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/cavo-wordmark-dark.svg">
    <img src="assets/cavo-wordmark.svg" alt="Cavo" width="236" height="66">
  </picture>
</h1>

C# と Web の技術で Windows のデスクトップアプリを作るためのフレームワークです。名前は、C# の C と WebView の V を 1 本でつないだものです。
窓は WinForms、画面は WebView2 の中の Vite + TypeScript、処理は C# で書きます。C# で interface を書くと、画面から型つきで呼べます。

```csharp
// C#: 契約を書く（sample/Sample.Contract）
[BridgeApi("parts")]
public interface IPartsApi
{
    Task<SearchPartsResponse> SearchAsync(SearchPartsRequest request);
}
```

```ts
// 画面: ビルドすると型ができているので、そのまま呼べる
const { items } = await bridge.parts.search({ keyword: "軸受" });
```

- **処理と画面が分かれる**: 画面は表示と入力だけ、判断は C#。画面だけをブラウザで開発でき、Web のテストの道具もそのまま使える
- **利用者の PC に何も入れなくてよい**: Windows 11 に入っている .NET Framework 4.8 と WebView2 ランタイムで動く
- **画面のライブラリを選べる**: 見本は React。SolidJS などにも替えられる
- **あとから Web アプリにしやすい**: 画面と処理を分けてあるので、移すときの作り直しが少なく済む
- **Visual Studio が要らない**: `.sln` も designer のファイルも無い。好きなエディターで書き、`dotnet` と `pnpm` のコマンドでビルドする
- **AI に任せやすい**: 考え方、守る決まり、手順（`AGENTS.md`、スキル）を同梱していて、版を上げると一緒に新しくなる
- **仕様とテストがずれない**: 画面の決まりを日本語で 1 行ずつ書き、同じ名前のテストを付ける。同じテストを、仮のデータと本物の C# の両方に流す
- **説明書が古くならない**: 人が読む「画面と処理の一覧」を、ビルドのたびにソースから作る（[見本の説明書](docs/app.md)）

## 外部への依存

世界標準の部品があるものは標準品を使い、小さく書けて標準品だと依存が大きく増えるものだけを自作しています。

| どこ | 依存 | 理由 |
|---|---|---|
| 配布する exe | `Microsoft.Web.WebView2` | WebView2 を使うための Microsoft 公式 SDK。避けられない |
| 配布する exe | `System.Text.Json` | .NET 標準の JSON。4.8 には入っていないので公式パッケージで足す（関連を含めて DLL 9 個、約 1.3 MB）。すべて Microsoft 製 |
| 画面側の土台（npm の `@ishibashi0112/cavo`） | なし | — |
| 見本の画面（`sample/web/`） | `react`、`react-dom` | 画面のライブラリ。別のものに替えられる |
| 開発 PC だけ | Vite、TypeScript、Playwright、fast-check、xunit、.NET 8 以降の SDK | 配布物には入らない |

- **自作しているもの**: 呼び出しの振り分け（`Dispatcher.cs`）、TypeScript の型の生成（`TypeGen`）、画面側の通信路（`client/`）
- **zod を使わない**のは、依存を減らすためというより、契約を C# と zod の 2 か所に書かないためです。画面から来た値の確認は C# がします。
  入力フォームの検証に zod を使いたければ、アプリ側で足しても土台には影響しません
- **既知の脆弱性**が使っているパッケージに見つかると、`dotnet build` が警告を出します（`NuGetAuditMode`）。
  `System.Text.Json` の版は、長期サポートの .NET 10（2028 年 11 月まで）に合わせています

## 構成

| パス | 内容 | 配布 |
|---|---|---|
| `src/Cavo` | 呼び出しの振り分け、使える型の決まり、JSON の設定、エラーの記録、設定ファイルの読み込み、ファイルの保存の受け口、窓の位置の記憶。WebView2 も WinForms も知らない（netstandard2.0） | exe に入る |
| `src/Cavo.WinForms` | exe の起動 `CavoApplication`（二重起動、起動で失敗したときの表示と記録）と、WebView2 とつなぐ `WebViewBridge`（開いた直後の「Loading…」、窓の位置の記憶、画面が止まったときの［読み直す］、「名前を付けて保存」も）（net48） | exe に入る |
| `src/Cavo.TypeGen` | C# の契約 → TypeScript の型と、人が読む説明書 `docs/app.md` | 開発 PC だけ |
| `client` | npm の `@ishibashi0112/cavo`。画面側の通信路（WebView2 / HTTP / モック）、確認・知らせ・入力のダイアログ、ファイルの保存、自動テストの部品（`@ishibashi0112/cavo/test`）と、上の `src/` と手引きをアプリに書き出すコマンド。React などに依存しない | 画面に入る |
| `sample` | 見本のアプリ。1 つの exe に部品在庫と棚卸の 2 画面が入っている | — |
| `AGENTS.md`、`docs/cavo`、`.claude/skills` | 手引き。人と AI が同じものを読む | — |
| `tests` | 土台の C# のテスト。画面側とコマンドのテストは `client/test`、見本のアプリのテストは画面のフォルダの `*.test.ts` | — |
| `RELEASING.md` | npm の `@ishibashi0112/cavo` を公開する手順 | — |

作ったアプリには、土台を npm の `@ishibashi0112/cavo` 1 つで届けます。画面側はふつうの npm のパッケージとして使い、C# の土台（`src/`）と手引きは `pnpm cavo sync` がアプリに書き出します。

## 動かす

必要なのは .NET SDK（8 以降）、Node.js（22.12 以降）、pnpm です。Visual Studio や .NET Framework の開発キットは要りません（4.8 用のビルドに要るファイルは、SDK が NuGet から取ってきます）。
`csharp/` で実行します。

```sh
pnpm install
pnpm dev                 # 画面だけ。モックのデータで動く（http://localhost:5173）
pnpm server              # 本物の C# を Web サーバーで動かす（別の端末で pnpm dev:http）

pnpm check               # 変更したら必ず通す（C# のビルド、仕様とテストの照らし合わせ、型チェック、テスト）
```

Mac と Linux では、`pnpm check` の前に一度だけ、テスト用のブラウザを入れます（`pnpm --filter sample-web exec playwright install chromium`）。Windows では、入っている Edge を使うので要りません。

exe（実行は Windows だけ。ビルドは Mac / Linux でもできる）:

```sh
# 配る形: 画面と exe をまとめてビルドする。画面は exe の隣の wwwroot に入る
pnpm build:exe
sample/Sample.Host/bin/Release/net48/Sample.Host.exe             # 画面の一覧が開く
sample/Sample.Host/bin/Release/net48/Sample.Host.exe stocktake   # 動いている exe の中に、棚卸の窓が増える

# 開発中: pnpm dev を動かしたまま、画面だけ開発サーバーから読む（PowerShell）
$env:CAVO_DEV_URL = "http://localhost:5173"
dotnet run --project sample/Sample.Host
```

Release でも `CAVO_DEV=1` を付けて起動すると、F12（開発者ツール）が使えます。

### エディター

どれでも構いません。VS Code なら、拡張機能は「C#」を入れます。「C# Dev Kit」は .NET Framework に対応していないので使いません。
C# の処理を 1 行ずつ止めて調べるときは、`Sample.WebHost` を動かすのが簡単です。exe と同じ `Sample.Impl` が、新しい .NET の上で動きます。

## 開発する

| やりたいこと | 読むもの |
|---|---|
| なぜこの形なのか、どこに何を書くか | [docs/cavo/concept.md](docs/cavo/concept.md) |
| 画面や機能を足す | [.claude/skills/cavo-add-screen/SKILL.md](.claude/skills/cavo-add-screen/SKILL.md) |
| 契約の書き方、使える型 | [docs/cavo/contract.md](docs/cavo/contract.md) |
| エラー、スレッド、待っている間の表示、ダイアログ、ファイルの保存、通知 | [docs/cavo/calls.md](docs/cavo/calls.md) |
| 仕様とテスト | [docs/cavo/testing.md](docs/cavo/testing.md) |
| 仮のデータ | [docs/cavo/mock.md](docs/cavo/mock.md) |
| exe の起動、複数の窓、画面が止まったとき、画面に許す機能、操作している人 | [docs/cavo/launch.md](docs/cavo/launch.md) |
| 部品の一覧（引数と既定値） | [docs/cavo/reference.md](docs/cavo/reference.md) |
| 版ごとの変わったこと | [docs/cavo/changes.md](docs/cavo/changes.md) |

**AI に頼むとき**は、このフォルダを開いて「在庫の入庫画面を足して」のように頼むだけで済みます。
[AGENTS.md](AGENTS.md) に守る決まりがあり、AI はそこから上の文書と手順を読みます。Claude Code は `CLAUDE.md` 経由で同じものを読みます。
決まりを変えるときは、人向けと AI 向けに分けず、これらの文書を直してください。

### ソースから作る文書

正はいつもソースです。次の 2 つは手で書かず、ソースの説明から作ります。

| 文書 | 読む人 | 元のソース | 作り直すとき |
|---|---|---|---|
| `docs/app.md`（[見本のもの](docs/app.md)） | アプリに関わる人。画面、処理、データの項目、通知、利用者に見せるエラーが分かる | 契約の `///`、画面の `/** */`、C# の `BusinessException` | `pnpm gen`、`pnpm check`、C# のビルド |
| [docs/cavo/reference.md](docs/cavo/reference.md) | Cavo でアプリを作る人と AI | `src/` の `///`、`client/src/` の `/** */` | このリポジトリの `pnpm check` |

### 自分のアプリを始める

見本を写して、名前を替えて使います。土台（`src/` と `client/`）と手引き（`AGENTS.md`、`docs/cavo/`、`.claude/`）は写さず、npm の `@ishibashi0112/cavo` から入れます。例は、アプリの名前が `Warehouse` の場合です。

1. 新しいリポジトリに、このフォルダの `sample/`、`Directory.Build.props`、`global.json`、`.gitignore` を写す（`node_modules`、`bin`、`obj`、`dist` は写さない）
2. `sample` を `app` に、`Sample.Contract` などの 4 つのフォルダと `.csproj`、`Sample.Host.settings.example.json` を `Warehouse.Contract` などに変える
3. `app/` の中の文字を置き換える。`Sample.` は `Warehouse.`、`sample/` は `app/`、`sample-web` は `warehouse-web`
4. `app/web/package.json` の `"@ishibashi0112/cavo": "workspace:*"` を `"@ishibashi0112/cavo": "catalog:"` にする
5. 一番上に、次の `package.json` と `pnpm-workspace.yaml` を置く。`@ishibashi0112/cavo` の版は `pnpm-workspace.yaml` の 1 か所で決める

    ```json
    {
      "name": "warehouse",
      "private": true,
      "type": "module",
      "packageManager": "pnpm@11.18.0",
      "scripts": {
        "gen": "dotnet build app/Warehouse.Contract -v quiet -nologo",
        "dev": "pnpm --filter warehouse-web dev",
        "dev:http": "pnpm --filter warehouse-web dev:http",
        "server": "dotnet run --project app/Warehouse.WebHost",
        "build": "pnpm --filter warehouse-web build",
        "build:exe": "pnpm build && dotnet build app/Warehouse.Host -c Release -nologo",
        "check": "cavo sync --check && dotnet build app/Warehouse.Host -v quiet -nologo && dotnet build app/Warehouse.WebHost -v quiet -nologo && cavo spec && pnpm typecheck && pnpm test",
        "typecheck": "pnpm -r typecheck",
        "test": "pnpm -r --if-present test"
      },
      "devDependencies": {
        "@ishibashi0112/cavo": "catalog:"
      }
    }
    ```

    ```yaml
    packages:
      - app/web

    catalog:
      '@ishibashi0112/cavo': 0.6.0

    allowBuilds:
      esbuild: true
    ```

6. `pnpm install` の後に `pnpm cavo sync` を実行する。`src/` に C# の土台が、`AGENTS.md`、`CLAUDE.md`、`docs/cavo/`、`.claude/skills/` に手引きが書き出される
7. `Program.cs` の `AppName`（`"Cavo.Sample"`）を、自分のアプリの名前にする。利用者の PC に作るフォルダ（`%LOCALAPPDATA%`）の名前になるので、ほかのアプリと重ならないものにする
8. `AGENTS.md` の初めに、このアプリだけの決まり（何のアプリか、気をつけること）を書く。`cavo:begin` から `cavo:end` までは Cavo のものなので触らない
9. `pnpm check` を通す。`docs/app.md` ができる。`src/` と手引きも含めて、すべてをコミットする

`src/` と手引きは手で直しません。直すと `pnpm check` の最初の `cavo sync --check` が止めます。足りない所があったら、アプリで直さず Cavo 本体に直しを頼みます。
見本の画面（部品在庫、棚卸）は、自分の画面ができたら、フォルダごと消してかまいません（決まりとテストも一緒に消えます。`web/src/contract.test.ts` の値は自分のものに替えます）。書き方の手本は `node_modules/@ishibashi0112/cavo/sample/` にいつもあります。

### 土台を新しくする

AI に「Cavo を新しくして」と頼むと、`cavo-upgrade` の手順で行います。自分でするときは次のとおりです。

1. `pnpm-workspace.yaml` の `catalog` で、`@ishibashi0112/cavo` の版を上げる
2. `pnpm install` の後に `pnpm cavo sync` を実行する。`src/` と手引きが新しい版に書き直され、git の差分で何が変わったかが分かる
3. `docs/cavo/changes.md` の「アプリで直すこと」を行う
4. `pnpm check` を通して、`src/` と手引きごとコミットする

画面側、C# の土台、手引きは、いつも同じ版になります。

## React に縛られない

画面と C# の間にあるのは、`Promise` を返す関数と、購読をやめる関数を返す `on` だけです。
npm の `@ishibashi0112/cavo`、`bridge.generated.ts`、`bridge.ts`、`mock.ts` は React を使っていないので、画面のライブラリを替えてもそのまま使えます。
2026-12-31 に SolidJS 2.0.6 の画面から、これらのファイルを無変更で使えることを確かめました。

## あとから Web アプリにするとき

デスクトップアプリのためのフレームワークですが、画面と処理が窓に依存しないので、Web アプリへの移行は比較的簡単です。
`sample/Sample.WebHost` がその形で、exe と同じ `Sample.Impl` を ASP.NET Core で動かします。画面側は通信路を `httpTransport` に替えるだけです。

本番で使うには、次の 3 つを足します。

- 利用者の認証（この見本はいつも同じ人になる）。`ICurrentUser` をリクエストごとの人を返すものに替える
- 通知を、頼んだ人だけに送る仕組み（この見本は全員に送る）
- .NET Framework 専用の DB ドライバーを使っている場合は、新しい .NET 用への入れ替え
