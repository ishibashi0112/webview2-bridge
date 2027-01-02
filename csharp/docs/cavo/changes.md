# 版ごとの変わったこと

新しい版が上です。版を上げるときは、今の版より上の「アプリで直すこと」を下から順に行います（手順は `.claude/skills/cavo-upgrade/SKILL.md`）。
`src/`、`docs/cavo/`、`.claude/skills/cavo-*/` は `pnpm cavo sync` が書き直すので、ここには書きません。

## 0.6.0

できるようになったこと

- **画面と C# の自動テスト。** `@ishibashi0112/cavo/test` で、同じテストを仮のデータと本物の C#（`*.WebHost`）の両方に流す。応答を止める、届かなかったことにする、ほかの人が先に保存する、も試せる（[testing.md](testing.md)）
- **契約のテスト。** 契約にあるすべての処理を、いろいろな値で自動で呼ぶ。仮のデータが C# と同じ答えを返すかも確かめる
- **仕様とテストの紐づけ。** 画面の決まりを `spec.md` に 1 行ずつ書き、同じ名前のテストを書く。`pnpm cavo spec` が、テストの無い決まりと、文のずれを見つけて止める。`docs/app.md` から決まりへのリンクも付く
- 見本の在庫の画面で、保存の応答を待つ間に別の部品を選ぶと前の部品に戻る不具合と、ほかの人が先に保存した値を黙って上書きする不具合を直した

アプリで直すこと

- `web/package.json` の `devDependencies` に `"@playwright/test": "^1.66.0"` と `"fast-check": "^5.0.1"` を、`scripts` に `"test": "playwright test"` を足す。どちらも開発用で、配布物には入らない
- 見本の `web/playwright.config.ts` を写し、`server` を自分の `*.WebHost` にする。`web/tsconfig.json` の `include` に `"playwright.config.ts"` を足す
- `web/src/contract.test.ts` を作る（[testing.md](testing.md) の「契約のテスト」）。`*.WebHost` が仮の DB かテスト用の DB につながることを、先に確かめる
- 一番上の `package.json` の `check` で、`pnpm typecheck` の前に `cavo spec && ` を足す。`test` に `pnpm -r --if-present test` が無ければ足す
- `.gitignore` に `test-results/` と `playwright-report/` を足す
- 今ある画面の `spec.md` は、一度に書かなくてよい。次に直す画面から、決まりを書いて人に見せ、テストを付ける
- 見本を写して作った一覧と編集の画面があれば、上の 2 つの不具合が無いかを見る（見本の `StockScreen.tsx` の `editing` と、`PartsApi.cs` の `UpdatedAt`）

## 0.5.0

できるようになったこと

- **手引きも `pnpm cavo sync` で届く。** `docs/cavo/`、`.claude/skills/cavo-add-screen`、`.claude/skills/cavo-upgrade`、`AGENTS.md` の Cavo の決まり。これまでは写しだったので、版を上げても古いままだった
- **人が読む説明書 `docs/app.md` が、ビルドのたびにソースから作られる。** 画面、処理、データの項目、通知、利用者に見せるエラーの一覧
- **窓を覚える。** 前に閉じたときの位置・大きさ・最大化で開く（[launch.md](launch.md) の「窓の位置と大きさ」）
- **立て直す。** 画面が落ちたら記録に残し、窓に［読み直す］を出す
- **守る。** カメラや位置情報などは利用者に聞かずに断り、右クリックは編集の項目だけにする。見本のビルドに Content-Security-Policy が入った（[launch.md](launch.md) の「画面にさせないこと」）
- 見本のアプリが `node_modules/@ishibashi0112/cavo/sample/` に入った。土台の部品の一覧 [reference.md](reference.md) と、考え方 [concept.md](concept.md) を足した

アプリで直すこと

- `AGENTS.md` から、Cavo の決まりの写し（構成、作業の前に読むもの、必ず守ること、終わる前に確かめること）を消し、アプリだけの決まりを残す。`pnpm cavo sync` が、消した所の代わりになる決まりを最後に足す
- `docs/contract.md`・`calls.md`・`mock.md`・`launch.md` と `.claude/skills/add-screen/` の写しを消す。アプリのことを書き足していたら、`docs/` の別のファイルか `README.md` に移す
- `*.Contract.csproj` に説明書の設定を足す。`TypeGenOutput` の下に次の 2 行を書き、`Exec` の `Command` の最後に ` &quot;$(AppDocument)&quot; &quot;$(AppFolder)&quot;` を足す（見本の `Sample.Contract/Sample.Contract.csproj` と同じ）

    ```xml
    <AppDocument>$(MSBuildProjectDirectory)\..\..\docs\app.md</AppDocument>
    <AppFolder>$(MSBuildProjectDirectory)\..</AppFolder>
    ```

- `web/vite.config.ts` に、見本の `contentSecurityPolicy` を写す。`pnpm build` した画面でも動かし、止められるものが無いかを確かめる
- カメラなどを使う画面があれば、`*.Host/ScreenForm.cs` に `AllowedPermissions` を足す。窓の位置を覚えさせないなら `RememberWindow = false`
- できた `docs/app.md` を読み、説明が空の項目や、人が読んで分からない説明があれば、契約の `///` と画面の `/** */` を直す

## 0.4.0

できるようになったこと

- exe を開いた直後に「Loading…」を出す（`WebViewBridgeOptions.Loading`）。何もしなくても、白地に灰色の文字が出る

アプリで直すこと

- `*.Host/ScreenForm.cs` の `WebViewBridgeOptions` に `Loading` を書き、色を画面の背景に合わせる（[launch.md](launch.md) の「開いた直後の表示」）
- `web/index.html` の `#root` の中に `.cavo-loading` の表示を入れる（見本の `web/index.html`）

## 0.3.0

できるようになったこと

- 確認・知らせ・入力のダイアログ `confirmDialog`・`noticeDialog`・`inputDialog`
- ファイルの保存 `saveFile`。exe では「名前を付けて保存」、ブラウザではダウンロード

アプリで直すこと

- 自分で書いたダイアログとファイルの保存を、土台のものに替える（[calls.md](calls.md)）
- 保存を使う exe は、`*.Host/ScreenForm.cs` の `WebViewBridgeOptions` に `FileSave = new FileSaveOptions()` を書く

## 0.2.0

できるようになったこと

- 起動で失敗したら、必ず理由をダイアログに出して記録に残す（`CavoApplication`、`StartupException`）
- 設定ファイルの読み込み `JsonSettings`。読めないときは、行と直し方を出す
- 画面の JavaScript の想定外のエラーも、exe の記録に残る

アプリで直すこと

- `*.Host/Program.cs` の二重起動の処理を `CavoApplication` に替え、`CreateWindow` だけを書く（[launch.md](launch.md)、見本の `Sample.Host/Program.cs`）
- 設定ファイルの読み込みを `JsonSettings.Load<T>` に替える（見本の `Sample.Host/HostSettings.cs`）

## 0.1.0

最初の版です。
