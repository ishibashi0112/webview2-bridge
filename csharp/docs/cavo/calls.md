# 呼び出し・エラー・通知

画面から C# を呼ぶのは `bridge` だけです。つなぎ先は `web/src/bridge.ts` が選ぶので、どれで動かしても画面のコードは同じです。

| 動かし方 | つなぎ先 | 動く C# |
|---|---|---|
| exe（`hasWebView2()` が true） | `webView2Transport()` | exe の中の業務の処理 |
| `pnpm dev` | `mockTransport(createMock)` | 無い。`web/src/mock.ts` の仮のデータ |
| `pnpm dev:http` と `pnpm server` | `httpTransport({ baseUrl: "/api" })` | Web サーバーの中の、exe と同じ業務の処理 |

C# の側では、`Dispatcher` が呼び出しの名前（`parts.search`）から実装を選びます。アプリが書くのは `Apis.cs` の `Register` の 1 行だけで、書き忘れは起動のときにエラーになります。

## エラー

呼び出しが失敗すると、どのつなぎ先でも `BridgeError` が投げられます。

| 種類 | C# | 画面 |
|---|---|---|
| 利用者に見せる（入力の間違い、在庫不足など） | `throw new BusinessException("在庫数は 0 以上で入力してください", "qty");` | `isBusinessError(e)` が true。`e.message` をそのまま出し、`errorField(e)`（`"qty"`）の入力欄に付ける |
| 想定外（DB につながらない、バグなど） | 何もしない。例外を握りつぶさない | 決まった文面を出す（`shared/text.ts` の `messageOf`） |

- 2 つ目の引数は、要求のプロパティの画面側の名前（先頭が小文字）。どの欄の問題でもなければ省く
- 想定外の例外の内容は画面に出さず（開発モードでは出る）、利用者の PC の `%LOCALAPPDATA%\<アプリ名>\logs\error-日付.log` に残る。書いているのは土台の `WebViewBridge` で、アプリで足すものは無い。アプリ名は `Program.cs` の `AppName` で決める
- 画面の JavaScript の想定外のエラー（捕まえていない例外と、`catch` していない Promise の失敗）も、exe では同じファイルに残る。業務エラーは残さない。`webView2Transport` がするので、アプリで足すものは無い
- exe の起動で失敗したときと、窓のスレッドの想定外の例外も同じファイルに残り、ダイアログで知らせる（[launch.md](launch.md) の「起動で失敗したとき」）
- 窓を閉じるなど、画面からの呼び出しでない所のエラーは `_bridge.ErrorLog.Write("場所", ex)` で同じファイルに残す
- 記録には例外の文面がそのまま入る。例外の文面にパスワードや接続文字列を入れない
- 入力の確認は必ず C# でする。画面側の確認は、早く気づかせるための補助

## C# の実装が動くスレッド

- 窓とは別のスレッドで動くので、DB の処理中も窓は固まらない
- 同時に呼ばれることがある。実装クラスのフィールドに途中の状態を持たせない
- 応答の時間切れは既定では無い

ファイル選択などのダイアログは窓のスレッドで開く必要があり、業務の処理（`*.Impl`）は WinForms を参照しません。
`*.Impl` に interface（例: `IFilePicker`）を作り、`*.Host` で `bridge.RunOnUiThreadAsync(...)` を使って実装して渡します。
画面で作ったファイルの保存は土台にあります（下の「ファイルの保存」）。

## 待っている間の表示

押してから結果が出るまでは、React の `useTransition` で待ちを表します。土台に部品はありません。

```tsx
const [pending, startTransition] = useTransition();

function load() {
  startTransition(async () => {
    try {
      const result = await bridge.parts.search({ keyword });
      startTransition(() => setItems(result.items)); // await の後の更新も startTransition で包む
    } catch (e) {
      setError(messageOf(e)); // 包まないと、エラーは画面全体のエラーになる
    }
  });
}

<button type="button" onClick={load} disabled={pending}>{pending ? "読み込み中…" : "読み込む"}</button>
<div className="busy" hidden={!pending}>読み込み中…</div>
```

- 待っている間はボタンを押せなくする。2 回押しても 2 回呼ばない
- 0.3 秒より早く終わる処理で表示がちらつかないよう、表示は少し遅れて出す（`.busy { animation: busy-show 0s 0.3s both; } @keyframes busy-show { from { visibility: hidden; } }`）
- 表はそのまま残し、上に薄く重ねるか、件数の横に出す。表を消すと、読み終えたときに画面が跳ねる
- 進み具合が分かる処理は、通知で `<progress>` を出す（下の「通知」、見本の `web/src/screens/stocktake/`）

## 保存していない変更

画面に入力の途中があるときは、`@ishibashi0112/cavo` の `setUnsaved(true)` を呼び、保存したら `setUnsaved(false)` に戻します。

```tsx
useEffect(() => {
  setUnsaved(changed);
  return () => setUnsaved(false);
}, [changed]);
```

`true` の間は、次のときに確認が出ます。画面ごとに確認を書く必要はありません。

| とき | 確認を出すもの |
|---|---|
| exe の窓を閉じる | `ScreenForm.cs`。`WebViewBridge.HasUnsavedChanges` を見る |
| 別の画面へ移る、再読込する、ブラウザのタブを閉じる | ブラウザ標準の確認。文面は変えられない |

画面を移らずに入力欄だけを閉じるときは、`hasUnsaved()` を見て自分で確認を出します（見本の `web/src/screens/stock/StockScreen.tsx` の `select`）。

## 確認・知らせ・入力のダイアログ

`@ishibashi0112/cavo` の `confirmDialog`・`noticeDialog`・`inputDialog` を使います。`window.confirm`・`alert`・`prompt` は使いません（見出しにホスト名が出て、ボタンの文字も選べない）。

```ts
import { confirmDialog, inputDialog, noticeDialog } from "@ishibashi0112/cavo";

if (!(await confirmDialog("確定すると元に戻せません。確定しますか？", { ok: "確定する" }))) return;
await noticeDialog("確定しました。");
const name = await inputDialog("件名を入れてください", { value: "初期値" }); // ［キャンセル］は null
```

- 進むボタンの文字は「OK」ではなく、することを書く（`ok: "確定する"`、`ok: "捨てる"`）
- 確認は、最初は［キャンセル］が選ばれている。Enter を続けて押しても進まない。進むのが普通の確認だけ `focus: "ok"` にする
- 見出しは画面の題（`document.title`）。`title` で変え、`title: ""` で消す。左の印は `tone`（`info`・`warn`・`error`・`question`）
- 続けて呼ぶと、前が閉じてから次が出る。React に頼らないので、画面の外の処理からも呼べる
- 見た目は `.cavo-dialog` などのクラスで、アプリの CSS が必ず勝つ。色だけなら `--cavo-dialog-info` などの変数で変える（見本の `web/src/style.css`）。［キャンセル］には `secondary` のクラスも付く
- テストでは `data-testid` の `dialog`・`dialog-message`・`dialog-ok`・`dialog-cancel`・`dialog-input` を使う
- React で自分のダイアログを書くときは、`showModal()` の後に、最初に選ぶボタンへ `focus()` する。React の `autoFocus` は `showModal()` より先に動くので、先頭のボタンが選ばれてしまう

## ファイルの保存

画面で作ったファイル（Excel・CSV など）は、`@ishibashi0112/cavo` の `saveFile` で保存します。見本は部品在庫の［CSV で保存］です。

```ts
const result = await saveFile({
  fileName: "部品在庫.csv",
  content: "\uFEFF" + csv,   // 文字列は UTF-8。Excel で開く CSV は先頭に \uFEFF を付ける。Blob・Uint8Array も渡せる
  type: "text/csv",          // ブラウザでダウンロードするときの種類
  open: true,                // exe で、保存した後に Excel などで開く
});
```

| 動いている所 | すること | `result.status` |
|---|---|---|
| exe | C# が「名前を付けて保存」を出して書く。`open` なら既定のアプリで開く | `saved`（`path` が書いた場所）か `cancelled` |
| ブラウザ（`pnpm dev`・Web サーバー） | ブラウザのダウンロード。保存先はブラウザが決める | `downloaded` |

- exe で使うには、`ScreenForm.cs` の `WebViewBridgeOptions` に `FileSave = new FileSaveOptions()` を書く。最初に開くフォルダは `InitialFolder`。書かない exe では、直し方を書いたエラーになる
- 書けなかったとき（同じ名前のファイルを Excel で開いている、など）は OS の文の業務エラー。画面の `messageOf` でそのまま見せる
- ファイル名に使えない文字（`/` `:` など）は `_` になる
- 中身を作るのは画面の仕事。ファイルに書いてよいかの判断（権限など）が要るなら、中身を C# の API で作って返す

## 通知（C# から画面へ）

```csharp
[BridgeEvent("stocktakeProgress")]           // 契約に書く
public class StocktakeProgress { public int Percent { get; set; } }

_emitter.Emit(new StocktakeProgress { Percent = 50 });   // 実装から送る。_emitter は、コンストラクターで受け取った IBridgeEmitter
```

```ts
useEffect(() => bridge.on("stocktakeProgress", (p) => setPercent(p.percent)), []); // 戻り値で購読をやめる
```

進み具合の表示などの補助だけに使います。届かなくても、遅れて届いても、業務が正しく終わるように作ります。処理が終わったかどうかは、呼び出しの結果で決めます。
