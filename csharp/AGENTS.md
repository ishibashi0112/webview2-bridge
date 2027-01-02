# AI が開発するときの決まり

Cavo で作った Windows のデスクトップアプリです。窓は WinForms、画面は WebView2 の中の React、処理は C# で書きます。
Cavo は新しいフレームワークで、学習データにはありません。**推測で書かず、下の表の文書を読んでから書いてください。**

```
sample/
  Sample.Contract/     契約。画面と C# の約束。ここが唯一の正
  Sample.Impl/         業務の処理（C#）。API の一覧は Apis.cs
  Sample.Host/         exe の窓と起動。ふだんは触らない
  Sample.WebHost/      同じ処理を Web サーバーで動かす。ふだんは触らない
  web/src/screens/     画面。1 画面 1 フォルダ。一覧は index.ts
  web/src/shared/      画面どうしで使い回す部品
  web/src/mock.ts      C# なしで画面を動かす仮のデータ
src/                 フレームワーク本体の C#。npm の @ishibashi0112/cavo から pnpm cavo sync で書き出したもの。手で直さない
```

画面側のフレームワーク本体は npm の `@ishibashi0112/cavo` です（`import { setUnsaved } from "@ishibashi0112/cavo"`）。`src/` と `@ishibashi0112/cavo` は、アプリの都合で変えません。

## 作業の前に読むもの

| 作業 | 文書 |
|---|---|
| 画面を足す、画面に機能を足す | `.claude/skills/add-screen/SKILL.md` |
| 契約を書く、変える | `docs/contract.md` |
| エラー、時間のかかる処理、待っている間の表示、保存していない変更、ダイアログ、ファイルの保存、通知 | `docs/calls.md` |
| 仮のデータを C# の結果と食い違わせない、書く操作を試す | `docs/mock.md` |
| exe の起動、開いた直後の表示、起動で失敗したとき、設定ファイル、複数の窓、操作している人 | `docs/launch.md` |

## 必ず守ること

1. **契約は C# に書く。** `bridge.generated.ts` は手で直さない。契約を変えてビルドすると作り直される
2. **画面から C# を呼ぶのは `bridge` だけ。** `fetch`、`window.chrome.webview`、`AddHostObjectToScript` を使わない
3. **判断は C# に置く。** 計算、入力の確認、権限は `Sample.Impl`。画面は表示と入力だけを受け持つ
4. **利用者に見せるエラーは `BusinessException`。** 想定外の例外は握りつぶさず、そのまま投げる
5. **誰の操作かは `ICurrentUser` から取る。** 利用者の番号や権限を画面から受け取らない
6. **`Sample.Contract` と `Sample.Impl` は WinForms、WebView2、ASP.NET Core を参照しない。** Web アプリにもできる形を保つため
7. **実装は同時に呼ばれる。** 実装クラスのフィールドに途中の状態を持たせない
8. **業務のデータを `localStorage` などブラウザの中に保存しない**
9. **外部のパッケージを足す前に、人に確認する。** npm も NuGet も同じ
10. **Visual Studio を前提にしない。** `.sln` / `.slnx`、`*.Designer.cs`、`.resx` を作らない。窓はコードで書き、ビルドは `dotnet` と `pnpm` のコマンドで行う
11. 操作する要素と確かめたい要素に `data-testid="<画面>-<役割>"` を付ける

## 終わる前に確かめること

- `pnpm check` を通す（C# のビルド、型チェック、テスト）
- 画面を変えたら、`pnpm dev` で開いて実際に操作する（`http://localhost:5173/?screen=画面の名前`）
- C# の処理を変えたら、`pnpm server` と `pnpm dev:http` で本物の C# につないで操作する
- exe の起動は Windows でしか確かめられない。確かめていないことは、そう伝える
