---
name: cavo-add-screen
description: Cavo のアプリに画面を 1 つ足す、または既存の画面に C# の処理を伴う機能（ボタン、検索条件、項目など）を足すときの手順。決まり（spec.md）を書いて人に見せ、契約、テスト、実装、仮のデータ、画面の順に書き、最後に動かして確かめる。
---

# 画面や機能を足す

例として、入庫の画面 `receiving` を足します。既存の画面に機能だけを足すときは、6 と 7 の「新しい画面」の部分を飛ばします。

例の `Warehouse` はアプリの名前、`app/` はアプリのフォルダです。自分のアプリのものに読み替えます。

先に、`docs/app.md` で似た画面や処理がもう無いかを見て、近いものを読みます。無ければ見本（`node_modules/@ishibashi0112/cavo/sample/`）を読みます。一覧と編集は `web/src/screens/stock/` と `Sample.Impl/PartsApi.cs`、時間のかかる処理は `web/src/screens/stocktake/` と `Sample.Impl/StocktakeApi.cs`。
どこに何を書くかで迷ったら `docs/cavo/concept.md` の「どこに書くか」を見ます。

## 1. 決まりを書いて、人に見せる

`app/web/src/screens/receiving/spec.md` に、画面の決まりを 1 行ずつ書きます。書き方は `docs/cavo/testing.md`。

```md
# 入庫の決まり

- RECEIVING-01 品番と入庫数を入れて登録すると、変更後の在庫数を出す
- RECEIVING-02 入庫数が 1 より小さいときは、登録せずに、入庫数の欄の下に理由を出す
- RECEIVING-03 登録の応答を待つ間は、もう一度登録できない
```

頼まれたことをそのまま写すだけでなく、間違った入力、結果が無いとき、ほかの人と重なったとき、応答が遅い・届かないときも考えて書きます。
**書いたら、作る前に人に見せます。** 迷った所は質問にします。すぐに返事をもらえないときは、自分が選んだ決まりで進め、最後にどこを自分で決めたかを伝えます。
既存の画面を変えるときも同じで、先に `spec.md` の行を足すか直します。

## 2. 契約を書く

`app/Warehouse.Contract/ReceivingContract.cs` を作ります。書き方、使える型、説明（`///`）の書き方は `docs/cavo/contract.md`。

```csharp
using System.Threading.Tasks;
using Cavo;

namespace Warehouse.Contract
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
        /// <summary>入庫する部品の品番</summary>
        public string PartNo { get; set; } = "";

        /// <summary>入庫数。1 以上</summary>
        public int Qty { get; set; }
    }
}
```

書いたら `pnpm gen` で `bridge.generated.ts` を作り直します。

## 3. テストを書く

`app/web/src/screens/receiving/receiving.test.ts` に、決まりの 1 行ごとに同じ名前のテストを書きます（`docs/cavo/testing.md`）。要素は、これから付ける `data-testid` で指します。
不具合の直しや機能の追加では、ここで動かして、**そのテストが思ったとおりの理由で落ちる**ことを見ます。
`app/web/src/contract.test.ts` の `values` に、新しい要求の項目の実際にある値を足します。

## 4. C# で実装する

`app/Warehouse.Impl/ReceivingApi.cs` を作り、`Apis.cs` に 1 行足します。

- 入力の確認はここでする。だめなら `throw new BusinessException("入庫数は 1 以上で入力してください", "qty");`
- 誰の操作かは、コンストラクターで受け取った `ICurrentUser` から取る

## 5. 仮のデータを足す

`app/web/src/mock.ts` に同じ名前の動きを足します。業務エラーも C# と同じ条件と文面で返します（`businessError("...", "qty")`）。
項目や計算が多い画面では手で書かず、C# の結果から作ります。番号を採る保存や確定は真似をしません。どちらもやり方は `docs/cavo/mock.md`。

## 6. 画面を書く

`app/web/src/screens/receiving/ReceivingScreen.tsx` を作り、コンポーネントを `export default` します。その前の `/** */` に、画面でできることを書きます（`docs/app.md` に載る）。

- 見出しは `shared/Header.tsx`、エラーの文面は `shared/text.ts` の `messageOf` を使う
- 業務エラーは `errorField(e)` の入力欄のそばに出す。欄が無ければ画面の上に出す
- 処理中はボタンを押せなくして、二重に送らない
- 入力の途中があることを `setUnsaved` で伝える。取り消せない操作の前は `@ishibashi0112/cavo` の `confirmDialog` で確かめる。知らせは `noticeDialog`、ファイルの保存は `saveFile`（`docs/cavo/calls.md`）
- 入力のたびに検索するときは、古い応答で新しい結果を上書きしない（見本の `StockScreen.tsx` の `stale`）。保存の応答も、届いたときに別のものを開いていないかを見る（同じファイルの `editing`）
- 空のとき、失敗したときの表示も作る
- 表などの大きなライブラリは、使う画面のファイルで import する。ほかの画面を開くときには読み込まれない

## 7. 画面の一覧に足す

`app/web/src/screens/index.ts` に 1 行足します。キーが画面の名前になり、起動の引数と URL の `?screen=` に使います。

```ts
receiving: { title: "入庫", load: () => import("./receiving/ReceivingScreen.tsx") },
```

`Warehouse.Host` と `Warehouse.WebHost` は変えません。

## 8. 確かめる

1. `pnpm check` を通す。作り直された `docs/app.md` を読み、足した画面と処理が、人が読んで分かる説明になっているかを見る
2. `pnpm dev` を動かし、`http://localhost:5173/?screen=receiving` を開いて操作する。うまくいく場合と、業務エラーになる場合の両方を試す
3. `pnpm server` と `pnpm dev:http` を動かし、本物の C# につないで同じ操作をする
4. できたものが `spec.md` のとおりかを、自分でもう一度読んで確かめる。作る間に決めたことがあれば、`spec.md` に行を足す
5. exe は Windows で `Warehouse.Host.exe receiving`。確かめられない環境なら、未確認だと伝える
