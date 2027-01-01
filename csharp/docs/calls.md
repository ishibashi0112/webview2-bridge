# 呼び出し・エラー・通知

画面から C# を呼ぶのは `bridge` だけです。つなぎ先（exe の WebView2、Web サーバー、仮のデータ）は `bridge.ts` が選ぶので、画面のコードは変わりません。

## エラー

| 種類 | C# | 画面 |
|---|---|---|
| 利用者に見せる（入力の間違い、在庫不足など） | `throw new BusinessException("在庫数は 0 以上で入力してください", "qty");` | `isBusinessError(e)` が true。`e.message` をそのまま出し、`errorField(e)`（`"qty"`）の入力欄に付ける |
| 想定外（DB につながらない、バグなど） | 何もしない。例外を握りつぶさない | 決まった文面を出す（`shared/text.ts` の `messageOf`） |

- 2 つ目の引数は、要求のプロパティの画面側の名前（先頭が小文字）。どの欄の問題でもなければ省く
- 想定外の例外の内容は画面に出さず（開発モードでは出る）、利用者の PC の `%LOCALAPPDATA%\<アプリ名>\logs\error-日付.log` に残る。書いているのは土台の `WebViewBridge` で、アプリで足すものは無い。アプリ名は `ScreenForm.cs` で決める
- 窓を閉じるなど、画面からの呼び出しでない所のエラーは `_bridge.ErrorLog.Write("場所", ex)` で同じファイルに残す
- 記録には例外の文面がそのまま入る。例外の文面にパスワードや接続文字列を入れない
- 入力の確認は必ず C# でする。画面側の確認は、早く気づかせるための補助

## C# の実装が動くスレッド

- 窓とは別のスレッドで動くので、DB の処理中も窓は固まらない
- 同時に呼ばれることがある。実装クラスのフィールドに途中の状態を持たせない
- 応答の時間切れは既定では無い

ファイル選択などのダイアログは窓のスレッドで開く必要があり、業務の処理（`Sample.Impl`）は WinForms を参照しません。
`Sample.Impl` に interface（例: `IFilePicker`）を作り、`Sample.Host` で `bridge.RunOnUiThreadAsync(...)` を使って実装して渡します。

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
