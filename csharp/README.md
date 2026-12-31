# ProtoBridge（仮の名前）

WinForms（C# / .NET Framework 4.8）の窓に WebView2 を置き、画面を Vite + TypeScript で書くための薄い土台です。
C# で interface を書くと、画面から型付きで呼べます。

```csharp
// C#: 約束を書く（sample/Sample.Contract）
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

## 外部への依存

世界標準の部品があるものは標準品を使い、小さく書けて標準品だと依存が大きく増えるものだけを自作しています。

| どこ | 依存 | 理由 |
|---|---|---|
| 配布する exe | `Microsoft.Web.WebView2` | WebView2 を使うための Microsoft 公式 SDK。避けられない |
| 配布する exe | `System.Text.Json` | .NET 標準の JSON。4.8 には入っていないので公式パッケージで足す（関連を含めて DLL 9 個、約 1.3 MB）。すべて Microsoft 製 |
| 画面側の土台（`client/`） | なし | — |
| 見本の画面（`sample/web/`） | `react`、`react-dom` | 画面のライブラリ。別のものに替えられる |
| 開発 PC だけ | Vite、TypeScript、xunit、.NET 8 以降の SDK | 配布物には入らない |

- **自作しているもの**: 呼び出しの振り分け（`Dispatcher.cs`）、TypeScript の型の生成（`TypeGen`）、画面側の通信路（`client/`）
- **zod を使わない**のは、依存を減らすためというより、約束を C# と zod の 2 か所に書かないためです。画面から来た値の確認は C# がします。
  入力フォームの検証に zod を使いたければ、アプリ側で足しても土台には影響しません
- **既知の脆弱性**が使っているパッケージに見つかると、`dotnet build` が警告を出します（`NuGetAuditMode`）。
  `System.Text.Json` の版は、長期サポートの .NET 10（2028 年 11 月まで）に合わせています

## 構成

| パス | 内容 | 配布 |
|---|---|---|
| `src/ProtoBridge` | 呼び出しの振り分け、使える型の決まり、JSON の設定。WebView2 も WinForms も知らない（netstandard2.0） | exe に入る |
| `src/ProtoBridge.WinForms` | WebView2 とつなぐ `WebViewBridge`（net48） | exe に入る |
| `src/ProtoBridge.TypeGen` | C# の約束 → TypeScript の型 | 開発 PC だけ |
| `client` | 画面側の通信路（WebView2 / HTTP / モック）。React などに依存しない | 画面に入る |
| `sample` | 動作確認用の小さなアプリ（部品在庫） | — |
| `tests` | C# のテスト。画面側のテストは `client/test` | — |

## 動かす

`csharp/` で実行します。

```sh
pnpm install
pnpm dev                 # 画面だけ。モックのデータで動く（http://localhost:5173）

dotnet build ProtoBridge.sln
pnpm server              # 本物の C# を Web サーバーで動かす（別の端末で pnpm dev:http）

pnpm test                # 画面側と C# のテスト
pnpm typecheck
```

exe（実行は Windows だけ。ビルドは Mac / Linux でもできる）:

```sh
# 配る形: 画面をビルドしてから exe をビルドすると、exe の隣の wwwroot に入る
pnpm build
dotnet build ProtoBridge.sln -c Release
sample/Sample.Host/bin/Release/net48/Sample.Host.exe

# 開発中: pnpm dev を動かしたまま、画面だけ開発サーバーから読む（PowerShell）
$env:WEBVIEW2_BRIDGE_DEV_URL = "http://localhost:5173"
dotnet run --project sample/Sample.Host
```

Release でも `WEBVIEW2_BRIDGE_DEV=1` を付けて起動すると、F12（開発者ツール）が使えます。

## 機能を 1 つ足す

1. `Sample.Contract` の interface にメソッドを足し、ビルドする（`pnpm gen` でもよい）。`sample/web/src/bridge.generated.ts` が作り直される
2. `Sample.Impl` に実装する（書くまで C# のビルドが通らない）
3. `sample/web/src/mock.ts` に仮の動きを足す（書くまで画面の型チェックが通らない）
4. 画面から `bridge.parts.新しいメソッド(...)` を呼ぶ

新しい API の interface を作ったときは、`MainForm.cs` に `Register(new XxxApi(...))` を 1 行足します。忘れると起動時に知らせます。

## 約束の決まり

- メソッドは `Task` か `Task<T>` を返し、引数は 0 個か、自作のクラス 1 個。名前の末尾の `Async` は画面側では取れる
- クラスは引数なしで作れて、プロパティは `{ get; set; }`。画面側では先頭が小文字になる（`PartNo` → `partNo`）
- `?` を付けたものだけが省略できる。付いていない値が無いと、C# の実装に届く前にエラーになる
- 使えない型を書くと、場所と使える型を示してビルドが止まる

| C# | TypeScript | 補足 |
|---|---|---|
| `string` `bool` | `string` `boolean` | |
| `int` `long` `double` `decimal` | `number` | JavaScript の数値は約 15 桁まで正確。`long` は超えるとエラー。`decimal` は黙って丸まるので、16 桁以上なら `string` にする |
| `DateTime` | `IsoDateTime`（`string`） | 画面が `toISOString()`（UTC）で送っても、C# では現地時刻になる |
| `enum` | 名前の文字列 | 選択肢に使える一覧も同じ名前で出る |
| `List<T>` `Dictionary<string, T>` | `T[]` `Record<string, T>` | 要素に null は入れられない |
| 自作のクラス | `interface` | `///` のコメントも写る |

## エラーと通知

- **利用者に見せるエラー**は `throw new BusinessException("在庫が足りません", "qty");`。画面では `isBusinessError(e)` で見分け、`errorField(e)` で入力欄が分かる
- **想定外の例外**の内容は画面に出さず、`Dispatcher.UnhandledException` に渡る。ログはここで取る（開発モードでは画面にも出る）
- **C# からの通知**は `[BridgeEvent]` を付けたクラスを `emitter.Emit(...)` で送り、画面は `bridge.on("名前", ...)` で受ける。
  進み具合の表示などの補助だけに使い、届かなくても業務が正しく終わるようにする
- **実装は画面とは別のスレッドで動く**ので、DB の処理中も窓は固まらない。同時に呼ばれることもあるので、実装クラスのフィールドに途中の状態を持たせない。
  ファイル選択などのダイアログは `bridge.RunOnUiThreadAsync(...)` を通す

## React に縛られない

画面と C# の間にあるのは、`Promise` を返す関数と、購読をやめる関数を返す `on` だけです。
`client/`、`bridge.generated.ts`、`bridge.ts`、`mock.ts` は React を使っていないので、画面のライブラリを替えてもそのまま使えます。
2026-12-31 に SolidJS 2.0.6 の画面から、これらのファイルを無変更で使えることを確かめました。

## Web アプリへ移る

`sample/Sample.WebHost` がその形です。exe と同じ `Sample.Impl` を ASP.NET Core で動かします。画面側は、通信路を `httpTransport` にするだけです。

移るときに足りないのは次の 3 つです。
- 利用者の認証（この見本には無い）
- 通知を、頼んだ人だけに送る仕組み（この見本は全員に送る）
- .NET Framework 専用の DB ドライバーを使っている場合は、新しい .NET 用への入れ替え
