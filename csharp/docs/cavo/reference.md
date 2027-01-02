# 土台の部品の一覧

Cavo にある部品と、引数・既定値の一覧です。Cavo のソースの説明から自動で作るので、入っている版と食い違いません。このファイルは手で直しません。
使い方と例は、[calls.md](calls.md)（画面から使うもの）、[testing.md](testing.md)（自動テスト）、[launch.md](launch.md)（窓と起動）、[contract.md](contract.md)（契約）にあります。

## 画面側（npm の `@ishibashi0112/cavo`）

```ts
import { confirmDialog, saveFile, setUnsaved } from "@ishibashi0112/cavo";
```

### BridgeError

`Error` の項目も使えます。

| 項目 | 説明 |
|---|---|
| `code: number` |  |
| `field: string \| undefined` | 結び付く入力欄（要求の JSON 名。"partNo" など） |

### errorField

業務エラーが結び付く入力欄。無ければ undefined

```ts
errorField(error: unknown): string | undefined
```

### isBusinessError

業務エラーか。true なら message をそのまま利用者に見せてよい

```ts
isBusinessError(error: unknown): error is BridgeError
```

### hasWebView2

exe の中（WebView2）で動いているか

```ts
hasWebView2(): boolean
```

### webView2Transport

exe の中で使う通信路。JSON-RPC 2.0 を postMessage に載せる

```ts
webView2Transport(options: WebView2Options = {}): Transport
```

### hasUnsaved

保存していない変更があるか。画面の中で入力欄を閉じる前などに使う

```ts
hasUnsaved(): boolean
```

### setUnsaved

保存していない変更があるかを伝える。true の間は、窓を閉じる前と、別の画面へ移る前に確認が出る。<br>
画面に 1 つの印なので、画面の中で変更の有無をまとめてから渡す。

```ts
setUnsaved(value: boolean): void
```

### confirmDialog

確かめてから進む。進むボタンを押したときだけ true。Esc と［キャンセル］は false

```ts
confirmDialog(message: string, options: ConfirmOptions = {}): Promise<boolean>
```

### inputDialog

文字を入れてもらう。Esc と［キャンセル］は null

```ts
inputDialog(message: string, options: InputOptions = {}): Promise<string | null>
```

### noticeDialog

知らせて、閉じるのを待つ

```ts
noticeDialog(message: string, options: NoticeOptions = {}): Promise<void>
```

### saveFile

画面で作ったファイル（Excel・CSV など）を利用者の PC に保存する。<br>
exe では C# が「名前を付けて保存」を出して書き、open なら既定のアプリで開く（WebViewBridgeOptions の FileSave で有効にする）。
exe の外（Web サーバー・画面だけのモック）では、ブラウザのダウンロードで保存する。<br>
書けなかったとき（同じ名前のファイルを Excel で開いている など）は、OS の文の業務エラー（isBusinessError）

```ts
saveFile(request: SaveFileRequest): Promise<SaveFileResult>
```

### httpTransport

Web サーバーに置いた同じ C# を呼ぶ通信路。Web アプリにするときは、WebView2 用の代わりにこれを渡すだけでよい。<br>
通知は Server-Sent Events（ブラウザ標準の EventSource。切れたら自動でつなぎ直す）で受ける。

```ts
httpTransport({ baseUrl }: HttpOptions): Transport
```

### businessError

C# の throw new BusinessException(message, field) と同じエラー

```ts
businessError(message: string, field?: string): BridgeError
```

### mockTransport

C# なしで画面だけを動かす通信路。例:<br>
`mockTransport<BridgeApi, BridgeEvents>((emit) => ({ parts: { search: () => ({ items: [] }), ... } }))`

```ts
mockTransport<Api, Events>( create: (emit: MockEmit<Events>) => MockApi<Api>, { delayMs = 100 }: MockOptions = {}, ): Transport
```

### Transport

通信路。生成された createBridge はこれだけを使う。<br>
戻り値は Promise と「購読をやめる関数」だけなので、React でも SolidJS でも素の JavaScript でも使える。

| 項目 | 説明 |
|---|---|
| `call(method: string, params?: unknown): Promise<unknown>` | C# のメソッドを呼ぶ。method は "parts.search" の形。失敗は BridgeError |
| `on(event: string, handler: (payload: unknown) => void): () => void` | C# からの通知を購読する。event は "stocktakeProgress" の形 |

### WebView2Options

| 項目 | 説明 |
|---|---|
| `timeoutMs?: number` | 応答を待つ上限。既定は 0 = 待ち続ける（ダイアログや重い処理を途中で失敗にしないため） |
| `reportErrors?: boolean` | 画面の想定外のエラー（捕まえていない例外と Promise の失敗）を、exe のエラーの記録に残す。既定は true |

### ConfirmOptions

`DialogOptions` の項目も使えます。

| 項目 | 説明 |
|---|---|
| `ok?: string` | 進むボタンの文字。「OK」より、することを書く（「確定する」「捨てる」）。既定は「OK」 |
| `cancel?: string` | 戻るボタンの文字。既定は「キャンセル」 |
| `focus?: "ok" \| "cancel"` | 最初に選んでおくボタン。既定は cancel（Enter を続けて押しても進まない） |

### DialogOptions

| 項目 | 説明 |
|---|---|
| `title?: string` | 見出し。既定は画面の題（document.title）。空文字なら見出しを出さない |
| `tone?: DialogTone` | 左の印。既定は、知らせが info、確認と入力が question |

### DialogTone

```ts
type DialogTone = "info" | "warn" | "error" | "question";
```

### InputOptions

`DialogOptions` の項目も使えます。

| 項目 | 説明 |
|---|---|
| `value?: string` | 最初に入れておく文字 |
| `ok?: string` | 既定は「OK」 |
| `cancel?: string` | 既定は「キャンセル」 |

### NoticeOptions

`DialogOptions` の項目も使えます。

| 項目 | 説明 |
|---|---|
| `ok?: string` | ボタンの文字。既定は「OK」 |

### SaveFileRequest

| 項目 | 説明 |
|---|---|
| `fileName: string` | 最初に出すファイル名（フォルダは含めない）。拡張子で「名前を付けて保存」の種類が決まる。ファイル名に使えない文字は _ になる |
| `content: Blob \| ArrayBuffer \| Uint8Array \| string` | 中身。文字列は UTF-8 で書く（Excel で開く CSV は、先頭に "\uFEFF" を付ける） |
| `type?: string` | ブラウザでダウンロードするときの種類（MIME）。既定は application/octet-stream |
| `title?: string` | 「名前を付けて保存」の題。既定は「名前を付けて保存」 |
| `open?: boolean` | exe で、書いた後に既定のアプリ（Excel など）で開く |

### SaveFileResult

```ts
type SaveFileResult =
  /** exe で、選ばれた場所に書いた */
  | { status: "saved"; path: string }
  /** exe で、利用者が［キャンセル］した */
  | { status: "cancelled" }
  /** exe の外。ブラウザのダウンロードに渡した（保存先はブラウザが決める） */
  | { status: "downloaded"; fileName: string };
```

### HttpOptions

| 項目 | 説明 |
|---|---|
| `baseUrl: string` | 例: "/api"。parts.search は POST /api/parts/search、通知は GET /api/events になる |

### MockApi

生成された BridgeApi と同じ形で、async を付けずに値を返してもよいもの

```ts
type MockApi<Api> = {
  [Name in keyof Api]: {
    [M in keyof Api[Name]]: Api[Name][M] extends (...args: infer A) => Promise<infer R> ? (...args: A) => R | Promise<R> : never;
  };
};
```

### MockEmit

画面へ通知を送る関数。モックの中から進捗などを流すのに使う

```ts
type MockEmit<Events> = <K extends keyof Events & string>(event: K, payload: Events[K]) => void;
```

### MockOptions

| 項目 | 説明 |
|---|---|
| `delayMs?: number` | 応答までの待ち時間。読み込み中の表示を確かめられるよう、既定で少し待つ |

## 自動テスト（npm の `@ishibashi0112/cavo/test`）

`playwright.config.ts` と `*.test.ts` だけが使います。Playwright の `expect` も、ここから import できます。

### cavoTests

playwright.config.ts の中身。web/src にある *.test.ts を、仮のデータと本物の C# の両方に流す。<br>
画面の開発サーバーと C# のビルドは自動で行う。pnpm dev や pnpm server を動かしている間でもよい。
`export default cavoTests({ server: "../Warehouse.WebHost" });`

```ts
cavoTests({ server }: CavoTestsOptions): PlaywrightTestConfig<{ target: TestTarget }>
```

### test

Playwright の test に、テスト中のアプリ app を足したもの。page など、Playwright のものもそのまま使える。<br>
テストが見ていなくても、C# の想定外の例外か、画面の捕まえていないエラーがあれば失敗にする。

### contractTests

契約にあるすべての処理を、契約どおりのいろいろな値で呼び、想定外の例外にならない（結果か業務エラーが返る）ことを確かめる。<br>
mock を渡すと、仮のデータが C# と同じ答えを返すかも確かめる（日時の値は比べない）。
処理を足すと、テストも自動で増える。落ちたときは、いちばん簡単な値まで縮めて知らせる。<br>
`contractTests(contract, { values: { partNo: ["BR-6204"] }, mock: createMock });`

```ts
contractTests(contract: Contract, options: ContractTestsOptions = {}): void
```

### CavoTestsOptions

| 項目 | 説明 |
|---|---|
| `server: string` | 本物の C# を動かす Web サーバーのプロジェクト。playwright.config.ts からの相対パス（"../Warehouse.WebHost"） |

### App

テスト中のアプリ。createBridge(app) とすると、画面の操作とは別に C# を呼べる（ほかの人が先に保存した、など）。

`Pick<Transport, "call" \| "on">` の項目も使えます。

| 項目 | 説明 |
|---|---|
| `open(screen: string): Promise<void>` | 画面を開く。名前は web/src/screens/index.ts のもの |
| `hold(method: string): Promise<HeldResponse>` | 次に呼ばれた 1 回の応答を、release か lose を呼ぶまで止める。method は "parts.save" の形 |
| `savedFile(action: () => Promise<unknown>): Promise<SavedFile>` | action（保存のボタンを押すなど）で、画面が saveFile に渡したファイルを受け取る |

### HeldResponse

止めている応答

| 項目 | 説明 |
|---|---|
| `arrived(): Promise<void>` | 画面がその処理を呼び、応答を待っている状態になるまで待つ |
| `release(): void` | 応答を画面に届ける |
| `lose(): void` | 応答が届かなかったことにする（通信が切れたときと同じ）。C# の処理は終わっている |

### SavedFile

画面が saveFile で保存したファイル

| 項目 | 説明 |
|---|---|
| `fileName: string` |  |
| `bytes: Uint8Array` | 中身。文字のファイルは new TextDecoder().decode(bytes) で読む（先頭の印は取れる） |

### ContractTestsOptions

| 項目 | 説明 |
|---|---|
| `values?: Readonly<Record<string, readonly unknown[]>>` | 実際にある値。キーは要求の項目の名前（partNo など）。でたらめな値に混ぜて使う。無いと、ほとんどが「登録されていません」で終わる |
| `prepare?: Readonly<Record<string, (request: never, bridge: Transport) => unknown>>` | 送る前に、要求を直す。キーは "parts.save" の形。読んだばかりの更新日時を付ける、など。bridge は createBridge に渡せる |
| `mock?: (emit: never) => object` | 仮のデータ（mock.ts の createMock）。渡すと、C# と同じ答えを返すかも確かめる |
| `notMocked?: readonly string[]` | 仮のデータと比べない処理（仮のデータでは保存しない、など） |
| `skip?: readonly string[]` | 試さない処理（機器を動かす、1 回に何分もかかる、など） |
| `runs?: number` | 処理ごとに試す回数。既定は 100。値は毎回同じなので、通ったり落ちたりはしない |

## C#（`src/Cavo`）

窓にも WebView2 にも頼らない部品です。`*.Contract` と `*.Impl` から使えます。

### BridgeApi

画面から呼べる API の interface に付ける。Name は画面側の名前空間（bridge.parts.search の "parts"）。<br>
メソッドは Task / Task&lt;T> を返し、引数は 0 個か、クラス 1 個。

| 書き方 | 説明 |
|---|---|
| `BridgeApiAttribute(string name)` |  |
| `string Name` |  |

### BridgeEvent

C# から画面へ送る通知のクラスに付ける。Name は画面側で購読する名前（bridge.on("stocktakeProgress", ...)）。<br>
通知は進捗表示などの補助だけに使う。届かなくても業務が正しく終わるように作る。

| 書き方 | 説明 |
|---|---|
| `BridgeEventAttribute(string name)` |  |
| `string Name` |  |

### BusinessException

利用者に見せる業務エラー。例: throw new BusinessException("在庫が足りません", "qty");

| 書き方 | 説明 |
|---|---|
| `BusinessException(string message, string? field = null)` |  |

### Dispatcher

画面からの呼び出しを、登録した C# の実装へ振り分ける。文字列を受けて文字列を返すだけで、WebView2 も HTTP も知らない。

| 書き方 | 説明 |
|---|---|
| `bool IncludeExceptionDetails` | true なら想定外の例外のメッセージも画面へ返す。開発中だけ true にする |
| `event Action<string, Exception>? UnhandledException` | 想定外の例外が起きたときに呼ばれる（引数はメソッド名と例外）。ログはここで取る |
| `Dispatcher Register(object implementation)` | [BridgeApi] の付いた interface の実装を登録する。例: dispatcher.Register(new PartsApi()); |
| `IReadOnlyList<string> FindMissingMethods(Assembly contract)` | 契約にあるのに登録していないメソッド。起動時に確かめると登録漏れに気づける |
| `Task<string?> HandleAsync(string requestJson)` | JSON-RPC 2.0 の要求を処理して応答を返す（WebView2 用）。例外は投げない。id の無い要求には null を返す |
| `Task<string> InvokeAsync(string method, string parametersJson)` | メソッドを 1 つ呼び、結果の JSON を返す（HTTP 用）。失敗は必ず BridgeException |
| `string ErrorJson(BridgeException error)` | エラーの JSON。{ code, message, data: { field } }。HTTP では本文にそのまま使う |
| `string NotificationJson<T>(T payload)` | 画面への通知の JSON。payload のクラスに [BridgeEvent] が要る |

### ErrorLog

想定外のエラーの記録。1 日 1 ファイル（error-yyyyMMdd.log）に足していく。<br>
画面には決まった文面しか出さないので、原因はここを見て調べる。

| 書き方 | 説明 |
|---|---|
| `ErrorLog(string folder)` |  |
| `string Folder` |  |
| `ErrorLog ForApp(string appName)` | アプリの記録の場所 %LOCALAPPDATA%\アプリ名\logs。exe の起動と窓が同じ場所に書く |
| `void Write(string where, Exception exception)` | 1 件書く。書けなくても例外は投げない（記録の失敗で、元のエラーの扱いを変えないため）<br>where: どこで起きたか。例: "stock parts.search" |
| `void Write(string where, string text)` | 1 件書く。画面側のエラーなど、例外の形で無いもの |

### IBridgeEmitter

C# から画面へ通知を送る口。実装は WebView2 用と Web サーバー用がそれぞれ持つ

| 書き方 | 説明 |
|---|---|
| `void Emit<T>(T payload)` | [BridgeEvent] の付いたクラスを画面へ送る。どのスレッドから呼んでもよい |

### Json

JSON の読み書き。中身は Microsoft の System.Text.Json で、ここでは契約（ContractType）に合わせた設定だけをする。<br>
必須の値が無い・型が違うときは JsonException になり、Path に場所が入る。

| 書き方 | 説明 |
|---|---|
| `string Serialize<T>(T value)` |  |
| `string Serialize(object? value, Type type)` | type は契約に書いた型。実際の値が派生クラスでも、契約に無いプロパティは出さない |
| `T Deserialize<T>(string json)` |  |
| `object Deserialize(string json, Type type)` |  |

### JsonSettings

exe の隣に置く設定ファイル（JSON）を読む。// のコメントと最後の , を許し、項目の名前は大文字と小文字を区別しない。<br>
読めないときは、何行目か、どう直すかを書いた StartupException を投げる。
手で書くファイルなので、書き間違いで exe が黙って終わらないようにするためのもの。

| 書き方 | 説明 |
|---|---|
| `T Load<T>(string path)` | ファイルが無ければ new T() を返す（すべて既定値で動く）<br>path: 設定ファイルの場所。exe の隣なら Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "名前.settings.json") |
| `T Parse<T>(string text, string path)` | 中身を読む。path は文に出すためだけに使う |

### StartupException

窓を開けない理由を、利用者にそのまま見せる例外。設定ファイルの誤り、登録されていない利用者など。<br>
CavoApplication.CreateWindow から投げると、文がいちばん手前のダイアログに出て、エラーの記録にも残る。
文には、利用者か管理者が次に何をすればよいかを書く。パスワードや接続文字列は入れない。

| 書き方 | 説明 |
|---|---|
| `StartupException(string message)` |  |
| `StartupException(string message, Exception innerException)` |  |

## C#（`src/Cavo.WinForms`）

窓の部品です。`*.Host` だけが使います。

### CavoApplication

exe の起動。1 つの exe で複数の窓を開き、もう一度起動されたら、動いている exe の中に窓を足す。<br>
アプリは CreateWindow（起動の引数から窓を作る）だけを書く。

起動で失敗しても黙って終わらないよう、次のことを引き受ける。
- 窓を作る途中の例外は、文をいちばん手前のダイアログに出し、エラーの記録（%LOCALAPPDATA%\アプリ名\logs）に残す
- 2 回目からの起動は、動いている exe に引数を渡してすぐ終わる。その exe が開く窓やダイアログが前に出られるよう、前に出す権利を譲る
- 窓のスレッドで起きた想定外の例外も、知らせて記録に残す（exe は終わらない）

二重起動の検出と引数の受け渡しは、.NET Framework に入っている WindowsFormsApplicationBase に任せる。

| 書き方 | 説明 |
|---|---|
| `CavoApplication(string appName)` | <br>appName: アプリの名前。エラーの記録の場所（%LOCALAPPDATA%\appName\logs）になる。WebViewBridgeOptions と同じ名前にする |
| `string AppName` |  |
| `ErrorLog ErrorLog` | エラーの記録。WebViewBridge と同じファイルに書く |
| `Form CreateWindow(IReadOnlyList<string> args)` | 起動の引数から窓を作って返す。最初の起動と、2 回目からの起動のたびに呼ばれる。同じ窓がもう開いていれば、新しく作らずにそれを返してよい（OpenWindows で探す）。返した窓は前に出る。開けないときは StartupException を投げる。文がそのまま利用者に見える。 |
| `IEnumerable<T> OpenWindows<T>()` | この exe で開いている窓のうち、型が T のもの |
| `void Run(Func<CavoApplication> create, string[] args)` | exe を動かす。Main から呼ぶ。[STAThread] static void Main(string[] args) => CavoApplication.Run(() => new MyApplication(), args); |
| `void ShowError(string message, string title = "開けませんでした")` | 開けなかったことなどを知らせる。窓がまだ無いときも、ほかの窓（コマンドプロンプトなど）の後ろに隠れないよう、いちばん手前に出す |
| `void ShowUnexpected(string action, Exception exception, string title = "開けませんでした")` | 想定外のエラー。中身は記録に残し、ダイアログには要点と記録の場所を出す<br>action: 何をしていたか。「起動するときに」「窓を開くときに」など |

### WebViewBridge

WebView2 と Dispatcher をつなぎ、画面を開く。<br>
`画面 → C#: postMessage → Dispatcher（別スレッド）→ 応答を postMessage で返す`
`C# → 画面: Emit → postMessage（どのスレッドから呼んでもよい）`<br>
土台の機能（画面の saveFile など）も同じ Dispatcher で受ける。名前は "cavo." で始まる

| 書き方 | 説明 |
|---|---|
| `WebViewBridge(WebView2 webView, WebViewBridgeOptions options)` |  |
| `Dispatcher Dispatcher` | API の実装を登録する。StartAsync の前に済ませる |
| `ErrorLog ErrorLog` | 想定外のエラーの記録（%LOCALAPPDATA%\アプリ名\logs）。画面から呼ばれた処理の例外と、画面の JavaScript の想定外のエラーは、自動でここに残る |
| `bool HasUnsavedChanges` | 画面に保存していない変更があるか（画面側の setUnsaved）。窓を閉じる前の確認に使う |
| `Task StartAsync()` | WebView2 を準備して画面を開く。Form の Load から 1 回だけ呼ぶ |
| `void Emit<T>(T payload)` |  |
| `Task<T> RunOnUiThreadAsync<T>(Func<T> action)` | 画面のスレッドで実行する。API の実装は別スレッドで動くので、ファイル選択などのダイアログはこれを通す。 |
| `void Dispose()` |  |

### WebViewBridgeOptions

| 書き方 | 説明 |
|---|---|
| `WebViewBridgeOptions(string appName)` | <br>appName: アプリの名前。WebView2 の作業フォルダとエラーの記録の場所（%LOCALAPPDATA%\appName）に使う。同じ名前の窓は、WebView2 のプロセスを共有する |
| `string AppName` |  |
| `string? Screen` | 開く画面の名前。URL の ?screen= で画面側に渡る。1 つの exe に複数の画面を入れるときに使う |
| `string WebRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wwwroot")` | 画面のファイル（vite build の dist）を置いたフォルダ。既定は exe の隣の wwwroot |
| `string? DevServerUrl` | Vite の開発サーバーの URL（http://localhost:5173）。指定すると WebRoot の代わりにこちらを開く |
| `bool DevMode` | 開発モード。true のときだけ F12（開発者ツール）と F5（再読込）などが効き、想定外の例外の内容も画面へ返る。本番で false にするのは、F5 で入力中の内容が確認なしに消えるのを防ぐため |
| `FileSaveOptions? FileSave` | 画面の saveFile（ファイルの保存）を受ける。null（既定）なら受けない。受けると、画面が作ったファイルを「名前を付けて保存」で選ばせて書き、頼まれれば既定のアプリで開く |
| `LoadingOptions? Loading = new LoadingOptions()` | 画面ができるまで窓に出す表示（WebView2 の立ち上げ中）。既定は白地に灰色の「Loading…」。null にすると出さない。画面の index.html にも同じ色・大きさの表示を置くと、切り替わりが見えない |
| `bool RememberWindow = true` | 窓の位置・大きさ・最大化を画面（Screen）ごとに覚え、次はそこに開く。既定は true。覚える場所は %LOCALAPPDATA%\appName\windows.json |
| `ISet<CoreWebView2PermissionKind> AllowedPermissions = new HashSet<CoreWebView2PermissionKind> { CoreWebView2PermissionKind.ClipboardRead }` | 画面に使わせるブラウザの機能。ここに無いもの（カメラ、マイク、位置情報、通知など）は、利用者に聞かずに断る。既定はクリップボードの読み取り（表への貼り付けに要る）だけ。足すときは AllowedPermissions = { CoreWebView2PermissionKind.Camera } |

### FileSaveOptions

| 書き方 | 説明 |
|---|---|
| `string? InitialFolder` | 「名前を付けて保存」で最初に開くフォルダ。指定しない・無いときは Windows が決める（前に保存したフォルダなど） |

### LoadingOptions

| 書き方 | 説明 |
|---|---|
| `string Text = "Loading…"` | 出す文字。"" にすると背景の色だけになる |
| `Color BackColor = Color.White` | 背景の色。画面の背景（index.html の html の background）と同じにする。WebView2 が画面を描く前の色にもなる |
| `Color ForeColor = Color.FromArgb(0x86, 0x8E, 0x96)` | 文字の色 |
| `Font? Font` | 文字の書体。null（既定）なら Segoe UI Semibold 15pt。画面の CSS の font: 600 20px "Segoe UI" と同じ大きさ |
