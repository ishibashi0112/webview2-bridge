# 起動・窓・操作している人

## 起動

```
Sample.Host.exe                      画面の一覧を開く
Sample.Host.exe stock                部品在庫の画面を開く
Sample.Host.exe stock --user 1002    利用者を指定して開く（見本用）
```

もう一度起動すると、引数だけが動いている exe に渡り、その中に窓が増えます。同じ人が同じ画面を開いていれば、その窓が前に出ます。
デスクトップのショートカットや、ほかのアプリからも同じ形で開けます。

画面の名前（`stock`）は、起動の引数、`web/src/screens/` のフォルダ名、`screens/index.ts` のキーで同じものを使います。英小文字とハイフンだけにします。

## 1 つの exe に入れる範囲

- WebView2 の本体は exe につき 1 組で済むので、画面ごとに exe を分けるよりメモリが少ない
- exe を入れ替えるには、その exe の窓を全部閉じる必要がある。落ちたときも全部閉じる
- 一緒に使い、一緒に更新する画面を 1 つの exe に入れ、そうでないものは exe を分ける

二重起動の検出と、2 回目の起動の引数の受け渡しは、土台の `CavoApplication` がします（中身は .NET Framework に入っている `WindowsFormsApplicationBase`）。
アプリが書くのは `Program.cs` の `CreateWindow`（起動の引数から窓を作る）だけです。

```csharp
[STAThread]
private static void Main(string[] args) => CavoApplication.Run(() => new SampleApplication(), args);

protected override Form CreateWindow(IReadOnlyList<string> args)
{
    var user = _db.FindUser(id) ?? throw new StartupException($"利用者 {id} は登録されていません。");
    return OpenWindows<ScreenForm>().FirstOrDefault(w => ...) ?? new ScreenForm(...);
}
```

## 開いた直後の表示

exe を開いてから画面ができるまでは、2 段で「Loading…」を出します。色と大きさをそろえると、同じ文字が途中から光り始めるように見え、切り替わりは見えません。

| 間 | 描くもの | 書く所 |
|---|---|---|
| WebView2 の立ち上げ中（最初の 1 秒ほど） | 窓（C#）。文字・背景の色・書体 | `ScreenForm.cs` の `WebViewBridgeOptions.Loading` |
| 画面の HTML を読んでから、React が描くまで | 画面。文字に光が流れる | `web/index.html` の `.cavo-loading` |

```csharp
Loading = new LoadingOptions { BackColor = ColorTranslator.FromHtml("#f3f6f5"), ForeColor = ColorTranslator.FromHtml("#98a6a7") },
```

- 書かなければ、白地に灰色の「Loading…」が出る。`Text` で文字を変え（`Text = "読み込み中…"`）、`Loading = null` で出さない
- 窓の表示は、画面の HTML を読み終えると消える。WebView2 が画面を描く前の一瞬も `BackColor` の色になり、白く光らない
- `BackColor` は画面の背景（`index.html` の `html { background }`）と、`ForeColor` は `.cavo-loading` の灰色と同じにする。書体の既定は Segoe UI Semibold 15pt で、CSS の `font: 600 20px "Segoe UI"` と同じ大きさ
- `.cavo-loading` は `#root` の中に置く。React が最初に描くときに消えるので、消す処理は要らない
- Windows の「アニメーション効果」を切っている PC では、光を流さない（`prefers-reduced-motion`）
- 押した後の待ちの表示は画面の仕事（`docs/calls.md` の「待っている間の表示」）

## 起動で失敗したとき

exe が何も出さずに終わることが無いよう、`CavoApplication` が次のことを引き受けます。アプリで足すものはありません。

| 起きたこと | 利用者に見えるもの |
|---|---|
| `CreateWindow` が `StartupException` を投げた（設定の誤り、登録されていない利用者など） | その文。いちばん手前のダイアログに出る |
| `CreateWindow` の中の想定外の例外 | 「窓を開くときに想定外のエラーが起きました」、例外の文、記録の場所 |
| 先に開いた exe が応答しない | 「先に開いている画面が応答しません」 |
| 窓を開いた後、窓のスレッドで起きた想定外の例外 | 「想定外のエラーが起きました」。exe は終わらず、ほかの窓の入力は残る |

- どれも `%LOCALAPPDATA%\<アプリ名>\logs\error-日付.log` に残る（`docs/calls.md` のエラーの記録と同じファイル）
- 2 回目からの起動は、動いている exe に引数を渡してすぐ終わります。ダイアログを出すのは動いている exe の側です。後ろに隠れないよう、起動された側が前に出す権利を譲り、ダイアログはいちばん手前に出します
- 利用者が次に何をすればよいかを、`StartupException` の文に書きます。パスワードや接続文字列は入れません
- 何も出ずに終わったように見えるときは、先に開いた exe が残っていないかを `tasklist | findstr <exe の名前>` で見ます

## 設定ファイル

接続先など、PC ごとに変わる値は exe の隣の JSON に書き、`JsonSettings.Load<T>(パス)` で読みます。見本は `Sample.Host/HostSettings.cs` と `Sample.Host.settings.example.json` です。

- ファイルが無ければ、すべて既定値で動く
- `//` のコメントと、最後の `,` を書いてよい。項目の名前は大文字と小文字を区別しない
- 読めないときは、何行目か、その行、直し方（パスの `\` は `\\` と 2 つ重ねる、など）を書いた `StartupException` になり、上の表のとおり利用者に見える
- 窓を開くたびに読む（`CreateWindow` の中で読む）。2 回目からの起動は動いている exe に届くので、設定を直せば exe を閉じなくても効く
- 接続文字列などを書くので、リポジトリには入れない（`*.settings.json` は `.gitignore` 済み）。書き方の見本は `*.settings.example.json` として入れる

## 操作している人

誰の操作かは C# の `ICurrentUser` だけが知っています。画面から受け取らないので、画面の値を書き換えて他人として保存することはできません。
窓ごとに持つので、別の人が同じ PC で開き直しても、前の窓の人と混ざりません。

見本は、指定が無ければいつも同じ人になります。本番では、アプリに合う方法で決めてください。変えるのは `Program.cs` で利用者を引く 1 か所です。

| 使い方 | 決め方 |
|---|---|
| 1 人ずつ自分の Windows アカウントを使う | Windows のログオン名（`WindowsIdentity.GetCurrent().Name`）から利用者を引く |
| PC やアカウントを共有する | アプリにログイン画面を作る |
| ログイン済みの別のアプリから起動する | そのアプリが使い捨ての番号を DB に書いて引数で渡し、exe が利用者と引き換える。1 回使うか 1 分ほど経ったら無効にする |

`--user` の番号は打ち替えられるので、そのまま本番に使わないでください。パスワードも引数で渡しません。引数はタスク マネージャーなどから見えます。
