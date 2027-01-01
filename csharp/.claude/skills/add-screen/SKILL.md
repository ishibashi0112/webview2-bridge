---
name: add-screen
description: 画面を 1 つ足す、または既存の画面に C# の処理を伴う機能を足すときの手順。契約、実装、仮のデータ、画面の順に書き、最後に動かして確かめる。
---

# 画面や機能を足す

例として、入庫の画面 `receiving` を足します。既存の画面に機能だけを足すときは、4 と 5 の「新しい画面」の部分を飛ばします。

先に、近い見本を読みます。一覧と編集は `screens/stock/` と `PartsApi.cs`、時間のかかる処理は `screens/stocktake/` と `StocktakeApi.cs`。

## 1. 契約を書く

`sample/Sample.Contract/ReceivingContract.cs` を作ります。書き方と使える型は `docs/contract.md`。

```csharp
using System.Threading.Tasks;
using Cavo;

namespace Sample.Contract
{
    /// <summary>入庫</summary>
    [BridgeApi("receiving")]
    public interface IReceivingApi
    {
        /// <summary>在庫数に入庫数を足し、変更後の部品を返す</summary>
        Task<Part> ReceiveAsync(ReceiveRequest request);
    }

    public class ReceiveRequest
    {
        public string PartNo { get; set; } = "";
        public int Qty { get; set; }
    }
}
```

## 2. C# で実装する

`sample/Sample.Impl/ReceivingApi.cs` を作り、`Apis.cs` に 1 行足します。

- 入力の確認はここでする。だめなら `throw new BusinessException("入庫数は 1 以上で入力してください", "qty");`
- 誰の操作かは、コンストラクターで受け取った `ICurrentUser` から取る

## 3. 型を作り直し、仮のデータを足す

`pnpm gen` で `bridge.generated.ts` を作り直します。
次に `sample/web/src/mock.ts` に同じ名前の動きを足します。業務エラーも C# と同じ条件と文面で返します（`businessError("...", "qty")`）。
項目や計算が多い画面では手で書かず、C# の結果から作ります。番号を採る保存や確定は真似をしません。どちらもやり方は `docs/mock.md`。

## 4. 画面を書く

`sample/web/src/screens/receiving/ReceivingScreen.tsx` を作り、コンポーネントを `export default` します。

- 見出しは `shared/Header.tsx`、エラーの文面は `shared/text.ts` の `messageOf` を使う
- 業務エラーは `errorField(e)` の入力欄のそばに出す。欄が無ければ画面の上に出す
- 処理中はボタンを押せなくして、二重に送らない
- 入力の途中があることを `setUnsaved` で伝える。取り消せない操作の前は `@ishibashi0112/cavo` の `confirmDialog` で確かめる。知らせは `noticeDialog`、ファイルの保存は `saveFile`（`docs/calls.md`）
- 入力のたびに検索するときは、古い応答で新しい結果を上書きしない（`StockScreen.tsx` の `stale`）
- 空のとき、失敗したときの表示も作る
- 表などの大きなライブラリは、使う画面のファイルで import する。ほかの画面を開くときには読み込まれない

## 5. 画面の一覧に足す

`sample/web/src/screens/index.ts` に 1 行足します。キーが画面の名前になり、起動の引数と URL の `?screen=` に使います。

```ts
receiving: { title: "入庫", load: () => import("./receiving/ReceivingScreen.tsx") },
```

`Sample.Host` と `Sample.WebHost` は変えません。

## 6. 確かめる

1. `pnpm check` を通す
2. `pnpm dev` を動かし、`http://localhost:5173/?screen=receiving` を開いて操作する。うまくいく場合と、業務エラーになる場合の両方を試す
3. `pnpm server` と `pnpm dev:http` を動かし、本物の C# につないで同じ操作をする
4. exe は Windows で `Sample.Host.exe receiving`。確かめられない環境なら、未確認だと伝える
