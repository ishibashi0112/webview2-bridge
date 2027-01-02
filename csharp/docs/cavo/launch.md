# 起動・窓・操作している人

## 起動

例は見本の exe です。アプリでは自分の exe の名前になります。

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
- 押した後の待ちの表示は画面の仕事（[calls.md](calls.md) の「待っている間の表示」）

## 窓の位置と大きさ

窓は、前に閉じたときの位置・大きさ・最大化で開きます。画面の名前（`Screen`）ごとに覚えるので、画面が違えば混ざりません。アプリで足すものはありません。

- 初めて開くときは、`ScreenForm.cs` の `ClientSize` の大きさで、Windows が決めた位置に開く
- 外したモニターに置いてあったときは、今あるモニターに収まる位置へ寄せる。画面より大きければ縮める
- 同じ画面の窓をもう 1 つ開くと、少しずらして開く。最後に閉じた窓の位置を次に使う
- 大きさを変えられない窓（`FormBorderStyle` が `FixedSingle` など）は、位置だけを戻す
- 覚える場所は `%LOCALAPPDATA%\<アプリ名>\windows.json`。消すと最初の大きさに戻る。壊れていても、書き込めなくても、exe は止まらない
- 覚えさせないときは `RememberWindow = false`（`WebViewBridgeOptions`）

## 起動で失敗したとき

exe が何も出さずに終わることが無いよう、`CavoApplication` が次のことを引き受けます。アプリで足すものはありません。

| 起きたこと | 利用者に見えるもの |
|---|---|
| `CreateWindow` が `StartupException` を投げた（設定の誤り、登録されていない利用者など） | その文。いちばん手前のダイアログに出る |
| `CreateWindow` の中の想定外の例外 | 「窓を開くときに想定外のエラーが起きました」、例外の文、記録の場所 |
| 先に開いた exe が応答しない | 「先に開いている画面が応答しません」 |
| 窓を開いた後、窓のスレッドで起きた想定外の例外 | 「想定外のエラーが起きました」。exe は終わらず、ほかの窓の入力は残る |

- どれも `%LOCALAPPDATA%\<アプリ名>\logs\error-日付.log` に残る（[calls.md](calls.md) のエラーの記録と同じファイル）
- 2 回目からの起動は、動いている exe に引数を渡してすぐ終わります。ダイアログを出すのは動いている exe の側です。後ろに隠れないよう、起動された側が前に出す権利を譲り、ダイアログはいちばん手前に出します
- 利用者が次に何をすればよいかを、`StartupException` の文に書きます。パスワードや接続文字列は入れません
- 何も出ずに終わったように見えるときは、先に開いた exe が残っていないかを `tasklist | findstr <exe の名前>` で見ます

## 画面が止まったとき

WebView2 の中身は exe と別のプロセスなので、メモリ不足などで画面だけが落ちることがあります。アプリで足すものはありません。

| 起きたこと | 利用者に見えるもの |
|---|---|
| その窓の画面が落ちた | 「画面が止まったため、表示できなくなりました」と［読み直す］。押すと画面を最初から開き直す。C# の側は動いたまま |
| 画面を表示する部品（WebView2）の本体が落ちた | 「窓を閉じます。もう一度開いてください」。同じ exe の窓は本体を共有しているので、全部閉じる |
| 画面が応答しない | 何も出さない。重い処理が終われば戻る |

- どれも `error-日付.log` に残る
- 落ちた画面の入力は残らない。未保存の確認（`setUnsaved`）も出さずに、開き直すか閉じる
- C# の処理の途中で画面が落ちても、処理は最後まで進む。開き直した画面で、保存できたかを読み直して確かめられるようにしておく

## 画面にさせないこと

画面に出すデータに、スクリプトの入った文字列が紛れ込んでも大事にならないよう、はじめから閉じてあります。

| 閉じてあるもの | 開けるとき |
|---|---|
| カメラ、マイク、位置情報、通知など。利用者に聞かずに断る。クリップボードの読み取り（表への貼り付け）だけは許す | `ScreenForm.cs` の `WebViewBridgeOptions` に `AllowedPermissions = { CoreWebView2PermissionKind.Camera }` と足す |
| 外のサーバーからの読み込みと送信、HTML に直接書いたスクリプト、`eval`（Content-Security-Policy） | `web/vite.config.ts` の `contentSecurityPolicy` に、要る相手だけを足す。例: 地図の画像なら `img-src` に `https://tile.example.com` |
| 右クリックの「再読み込み」「戻る」「印刷」など。入力が消えるため、コピーや貼り付けなど編集の項目だけを残す | 画面で `onContextMenu` を受けて、自分のメニューを出す |
| F5 などのブラウザのキー、開発者ツール | `DevMode`（Debug のビルドか `CAVO_DEV=1`）では、右クリックも含めて使える |
| ほかのサイトへの移動と、ほかのサイトからの C# の呼び出し | 開けられない。リンクは既定のブラウザで開く |

- Content-Security-Policy は `pnpm build` のときだけ入り、`pnpm dev` では効かない。外から何かを読む画面や、新しい npm の部品を足したときは、ビルドした画面でも動かす
- 止められたものは、開発者ツールのコンソールに `Content Security Policy` と出る
- 社内の API などを呼ぶときは、画面から直接つながず、契約を足して C# から呼ぶ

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
