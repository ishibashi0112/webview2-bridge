# Sample の画面と処理

このアプリにある画面と、画面から呼ぶ C# の処理の一覧です。ビルドのたびにソースから作り直すので、今のコードと食い違いません。
このファイルは直さず、元のソースの説明（C# の `///`、画面の `/** */`）を直してビルドしてください。

## 画面

画面（左）が、どの処理（右）を使うかの図です。

```mermaid
flowchart LR
  screen_stock["部品在庫"] --> api_parts(["部品の在庫"])
  screen_stock["部品在庫"] --> api_session(["操作している人"])
  screen_stocktake["棚卸"] --> api_session(["操作している人"])
  screen_stocktake["棚卸"] --> api_stocktake(["棚卸"])
```

### 部品在庫

部品の在庫を探し、在庫数と備考を直す。表は CSV で保存できる

開くときの名前は `stock`、ソースは [StockScreen.tsx](../sample/web/src/screens/stock/StockScreen.tsx)、画面の決まりは [spec.md](../sample/web/src/screens/stock/spec.md)。

| 使う処理 | すること |
|---|---|
| [parts.search](#partssearch) | 品番か品名の一部で探す。空なら全件 |
| [parts.save](#partssave) | 在庫数と備考を保存し、保存後の部品を返す |
| [session.get](#sessionget) | この窓を使っている人を返す |

### 棚卸

全部品を数えて、在庫金額の合計を出す。時間のかかる処理の進み具合を、C# からの通知で受ける見本

開くときの名前は `stocktake`、ソースは [StocktakeScreen.tsx](../sample/web/src/screens/stocktake/StocktakeScreen.tsx)、画面の決まりは [spec.md](../sample/web/src/screens/stocktake/spec.md)。

| 使う処理 | すること |
|---|---|
| [session.get](#sessionget) | この窓を使っている人を返す |
| [stocktake.run](#stocktakerun) | 全部品を数える。途中の進み具合は stocktakeProgress で届く |
| [stocktakeProgress](#stocktakeprogress)（通知） | 棚卸の進み具合 |

## 処理

### 部品の在庫（parts）

#### parts.search

品番か品名の一部で探す。空なら全件

使う画面: 部品在庫

渡す値:

| 項目 | 説明 | 中身 |
|---|---|---|
| `keyword` | 品番か品名の一部 | 文字列（省略できる） |
| `status` | この状態だけに絞る | [PartStatus](#partstatus)（省略できる） |

返る値:

| 項目 | 説明 | 中身 |
|---|---|---|
| `items` | 条件に合う部品 | [Part](#part) の一覧 |

#### parts.save

在庫数と備考を保存し、保存後の部品を返す

使う画面: 部品在庫

渡す値:

| 項目 | 説明 | 中身 |
|---|---|---|
| `partNo` | 直す部品の品番 | 文字列 |
| `qty` | 変更後の在庫数。0 以上 | 整数 |
| `note` | 変更後の備考。前後の空白は取る。省略すると消す | 文字列（省略できる） |
| `updatedAt` | 画面で開いたときの最終更新。その後にほかの人が保存していたら、上書きせずにエラーにする | 日時 |

返る値: [Part](#part)

### 操作している人（session）

#### session.get

この窓を使っている人を返す

使う画面: 部品在庫、棚卸

渡す値: なし

返る値:

| 項目 | 説明 | 中身 |
|---|---|---|
| `userName` | 氏名 | 文字列 |

### 棚卸（stocktake）

#### stocktake.run

全部品を数える。途中の進み具合は stocktakeProgress で届く

使う画面: 棚卸

渡す値: なし

返る値:

| 項目 | 説明 | 中身 |
|---|---|---|
| `count` | 数えた部品の種類 | 整数 |
| `totalAmount` | 在庫金額の合計（円） | 数値 |

## データ

上の処理でやりとりする値のうち、いくつかの所で使うものと、値の中に入るものです。

### Part

部品

| 項目 | 説明 | 中身 |
|---|---|---|
| `partNo` | 品番 | 文字列 |
| `name` | 品名 | 文字列 |
| `qty` | 在庫数 | 整数 |
| `unitPrice` | 単価（円） | 数値 |
| `status` | 在庫の状態 | [PartStatus](#partstatus) |
| `note` | 備考 | 文字列（省略できる） |
| `updatedAt` | 最終更新 | 日時 |
| `updatedBy` | 最終更新者 | 文字列 |

### PartStatus

在庫の状態。在庫数から決まる

| 選べる値 | 説明 |
|---|---|
| `InStock` | 在庫あり（20 個以上） |
| `Low` | 残りわずか（1〜19 個） |
| `OutOfStock` | 在庫切れ |

## 通知

C# から画面へ届く知らせです。進み具合の表示などの補助だけに使います。

### stocktakeProgress

棚卸の進み具合

受け取る画面: 棚卸

届く値:

| 項目 | 説明 | 中身 |
|---|---|---|
| `percent` | 0〜100 | 整数 |
| `partNo` | 今数えた部品の品番 | 文字列 |

## 利用者に見せるエラー

画面にそのまま出る文面です（C# の `BusinessException`）。`{ }` の中には、そのときの値が入ります。

| 文面 | 入力欄 | 出している所 |
|---|---|---|
| 在庫数は 0 以上で入力してください | `qty` | [PartsApi.cs](../sample/Sample.Impl/PartsApi.cs) |
| 開いた後に {part.UpdatedBy} さんが保存しています。閉じてから、もう一度選んでください | `updatedAt` | [PartsApi.cs](../sample/Sample.Impl/PartsApi.cs) |
| 品番 {request.PartNo} は登録されていません | `partNo` | [PartsApi.cs](../sample/Sample.Impl/PartsApi.cs) |
