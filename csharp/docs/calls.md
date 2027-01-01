# 呼び出し・エラー・通知

画面から C# を呼ぶのは `bridge` だけです。つなぎ先（exe の WebView2、Web サーバー、仮のデータ）は `bridge.ts` が選ぶので、画面のコードは変わりません。

## エラー

| 種類 | C# | 画面 |
|---|---|---|
| 利用者に見せる（入力の間違い、在庫不足など） | `throw new BusinessException("在庫数は 0 以上で入力してください", "qty");` | `isBusinessError(e)` が true。`e.message` をそのまま出し、`errorField(e)`（`"qty"`）の入力欄に付ける |
| 想定外（DB につながらない、バグなど） | 何もしない。例外を握りつぶさない | 決まった文面を出す（`shared/text.ts` の `messageOf`） |

- 2 つ目の引数は、要求のプロパティの画面側の名前（先頭が小文字）。どの欄の問題でもなければ省く
- 想定外の例外の内容は画面に出さず（開発モードでは出る）、利用者の PC の `%LOCALAPPDATA%\<アプリ名>\logs\error-日付.log` に残る。書いているのは土台の `WebViewBridge` で、アプリで足すものは無い。アプリ名は `Program.cs` の `AppName` で決める
- 画面の JavaScript の想定外のエラー（捕まえていない例外と、`catch` していない Promise の失敗）も、exe では同じファイルに残る。業務エラーは残さない。`webView2Transport` がするので、アプリで足すものは無い
- exe の起動で失敗したときと、窓のスレッドの想定外の例外も同じファイルに残り、ダイアログで知らせる（`docs/launch.md` の「起動で失敗したとき」）
- 窓を閉じるなど、画面からの呼び出しでない所のエラーは `_bridge.ErrorLog.Write("場所", ex)` で同じファイルに残す
- 記録には例外の文面がそのまま入る。例外の文面にパスワードや接続文字列を入れない
- 入力の確認は必ず C# でする。画面側の確認は、早く気づかせるための補助

## C# の実装が動くスレッド

- 窓とは別のスレッドで動くので、DB の処理中も窓は固まらない
- 同時に呼ばれることがある。実装クラスのフィールドに途中の状態を持たせない
- 応答の時間切れは既定では無い

ファイル選択などのダイアログは窓のスレッドで開く必要があり、業務の処理（`Sample.Impl`）は WinForms を参照しません。
`Sample.Impl` に interface（例: `IFilePicker`）を作り、`Sample.Host` で `bridge.RunOnUiThreadAsync(...)` を使って実装して渡します。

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

画面を移らずに入力欄だけを閉じるときは、`hasUnsaved()` を見て自分で確認を出します（`StockScreen.tsx` の `select`）。

## 確認と知らせのダイアログ

`web/src/shared/dialog.ts` の `confirmDialog` と `noticeDialog` を使います。`window.confirm` と `alert` は使いません。

```ts
if (!(await confirmDialog("確定すると元に戻せません。確定しますか？", "確定する"))) return;
```

- 進むボタンの文字は「OK」ではなく、することを書く（「確定する」「捨てる」）
- 最初は［キャンセル］が選ばれている。Enter を続けて押しても進まない
- React で自分のダイアログを書くときは、`showModal()` の後に、最初に選ぶボタンへ `focus()` する。React の `autoFocus` は `showModal()` より先に動くので、先頭のボタンが選ばれてしまう

## 通知（C# から画面へ）

```csharp
[BridgeEvent("stocktakeProgress")]           // 契約に書く
public class StocktakeProgress { public int Percent { get; set; } }

_emitter.Emit(new StocktakeProgress { Percent = 50 });   // 実装から送る
```

```ts
useEffect(() => bridge.on("stocktakeProgress", (p) => setPercent(p.percent)), []); // 戻り値で購読をやめる
```

進み具合の表示などの補助だけに使います。届かなくても、遅れて届いても、業務が正しく終わるように作ります。処理が終わったかどうかは、呼び出しの結果で決めます。
