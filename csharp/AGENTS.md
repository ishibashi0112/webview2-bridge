# AI が開発するときの決まり

ここは Cavo 本体のリポジトリです。アプリの見本は `sample/` です。**Cavo 本体（`src/`、`client/`、手引き）を変えるときは、先にリポジトリの一番上の `.claude/skills/change-cavo/SKILL.md`（ここからは `../.claude/skills/change-cavo/SKILL.md`）を読みます。**
下の `cavo:begin` から `cavo:end` までは、Cavo で作るアプリの `AGENTS.md` にも同じものが入ります（`pnpm cavo sync` が書く）。見本を直すときも、この決まりに従います。

<!-- cavo:begin ここから cavo:end までは pnpm cavo sync が書き直す。アプリだけの決まりは、この外に書く -->
## Cavo の決まり

このアプリは Cavo で作った Windows のデスクトップアプリです。窓は WinForms、画面は WebView2 の中の React、処理は C# で書きます。
Cavo は新しいフレームワークで、学習データにはありません。**推測で書かず、下の表の文書を読んでから書いてください。**

```
<アプリのフォルダ>/          app/ など（見本では sample/）
  *.Contract/          契約。画面と C# の約束。ここが唯一の正
  *.Impl/              業務の処理（C#）。API の一覧は Apis.cs
  *.Host/              exe の窓と起動。ふだんは触らない
  *.WebHost/           同じ処理を Web サーバーで動かす。ふだんは触らない
  web/src/screens/     画面。1 画面 1 フォルダ。一覧は index.ts。決まり spec.md と、そのテスト *.test.ts も同じフォルダ
  web/src/shared/      画面どうしで使い回す部品
  web/src/mock.ts      C# なしで画面を動かす仮のデータ
```

見本のアプリは `node_modules/@ishibashi0112/cavo/sample/` にあります（Cavo 本体のリポジトリでは `sample/`）。手引きに「見本の」とあるファイルはこの中です。書き方に迷ったら読みます。

### 作業の前に読むもの

| 作業 | 文書 |
|---|---|
| 初めて触る、どこに書くか迷った、手引きに無いことを決める | `docs/cavo/concept.md` |
| 今のアプリの画面・処理・エラーの文面を知る | `docs/app.md`（ソースから自動で作られる） |
| 画面を足す、画面に機能を足す | `.claude/skills/cavo-add-screen/SKILL.md` |
| 契約を書く、変える | `docs/cavo/contract.md` |
| エラー、時間のかかる処理、待っている間の表示、保存していない変更、ダイアログ、ファイルの保存、通知 | `docs/cavo/calls.md` |
| 画面の決まり（仕様）を書く、テストを書く、テストが落ちた | `docs/cavo/testing.md` |
| 仮のデータを C# の結果と食い違わせない、書く操作を試す | `docs/cavo/mock.md` |
| exe の起動、開いた直後の表示、窓の位置、起動で失敗したとき、画面が止まったとき、画面に許すこと（カメラなど、外のサーバー）、設定ファイル、複数の窓、操作している人 | `docs/cavo/launch.md` |
| Cavo に何があるか、引数と既定値を調べる | `docs/cavo/reference.md`（ソースから自動で作られる） |
| Cavo の版を上げる | `.claude/skills/cavo-upgrade/SKILL.md`、`docs/cavo/changes.md` |

### 必ず守ること

1. **契約は C# に書く。** メソッドと項目には `///` の説明を付ける。画面側の型と、人が読む説明書 `docs/app.md` に写る
2. **画面から C# を呼ぶのは `bridge` だけ。** `fetch`、`window.chrome.webview`、`AddHostObjectToScript` を使わない
3. **判断は C# に置く。** 計算、入力の確認、権限は `*.Impl`。画面は表示と入力だけを受け持つ
4. **利用者に見せるエラーは `BusinessException`。** 想定外の例外は握りつぶさず、そのまま投げる
5. **誰の操作かは `ICurrentUser` から取る。** 利用者の番号や権限を画面から受け取らない
6. **`*.Contract` と `*.Impl` は WinForms、WebView2、ASP.NET Core を参照しない。** Web アプリにもできる形を保つため
7. **実装は同時に呼ばれる。** 実装クラスのフィールドに途中の状態を持たせない
8. **業務のデータを `localStorage` などブラウザの中に保存しない**
9. **外部のパッケージを足す前に、人に確認する。** npm も NuGet も同じ
10. **Visual Studio を前提にしない。** `.sln` / `.slnx`、`*.Designer.cs`、`.resx` を作らない。窓はコードで書き、ビルドは `dotnet` と `pnpm` のコマンドで行う
11. 操作する要素と確かめたい要素に `data-testid="<画面>-<役割>"` を付ける
12. **土台にあるものを自作しない。** 先に `docs/cavo/reference.md` を見る。足りないものは、アプリの中にふつうの React か C# で書き、どのアプリでも要るものなら「Cavo 本体に足したい」と人に伝える
13. **画面の動きを足す・変えるときは、先に `spec.md` に決まりを 1 行で書いて人に見せ、同じ名前のテストを書く。** テストを通すために、決まりを緩めたり、テストを止めたりしない

### 手で直さないファイル

| ファイル | 直し方 |
|---|---|
| `web/src/bridge.generated.ts`、`docs/app.md` | 元のソース（契約、画面、業務の処理）を直して `pnpm gen`。一緒にコミットする |
| `src/`、`docs/cavo/`、`.claude/skills/cavo-*/`、この `cavo:begin`〜`cavo:end` | npm の `@ishibashi0112/cavo` から `pnpm cavo sync` が書き出す。`pnpm check` が違いを見つけて止める。直したいときは Cavo 本体に頼む |

### 終わる前に確かめること

- `pnpm check` を通す（C# のビルド、型チェック、仕様とテストの照らし合わせ、テスト）
- 画面を変えたら、`pnpm dev` で開いて実際に操作する（`http://localhost:5173/?screen=画面の名前`）
- C# の処理を変えたら、`pnpm server` と `pnpm dev:http` で本物の C# につないで操作する
- `docs/app.md` の差分を読み、変えたつもりの所だけが変わっているか、人が読んで分かる説明になっているかを見る
- exe の起動は Windows でしか確かめられない。確かめていないことは、そう伝える
<!-- cavo:end -->
